# FILE: secure_settings.py
"""
Secure Settings Manager - Provides encrypted storage for application settings
with integrity verification and tamper detection.
"""

import json
import sys
import os
import base64
import hashlib
import hmac
import secrets
from cryptography.hazmat.primitives.ciphers import Cipher, algorithms, modes
from cryptography.hazmat.primitives.kdf.pbkdf2 import PBKDF2HMAC
from cryptography.hazmat.primitives import hashes
from cryptography.hazmat.backends import default_backend
from typing import Dict, Any, Optional, Tuple


class SecureSettingsManager:
    """
    Manages encrypted storage and retrieval of application settings.
    
    Features:
    - AES-256 encryption of the entire settings file
    - PBKDF2 key derivation for password-based encryption
    - HMAC-SHA256 for integrity verification
    - Tamper detection
    - Secure file format (.dat instead of .json)
    """
    
    def __init__(self, settings_file: str = "settings.dat"):
        # Get the directory where the application executable/script is located
        if getattr(sys, 'frozen', False):
            # Running as compiled executable
            app_dir = os.path.dirname(sys.executable)
        else:
            # Running as Python script
            app_dir = os.path.dirname(os.path.abspath(sys.argv[0]))

        # Use absolute paths for settings files
        self.settings_file = os.path.join(app_dir, settings_file)
        self.legacy_json_file = os.path.join(app_dir, "settings.json")
        
        # Default encryption key for when no password is set
        # This provides basic obfuscation even without password protection
        self.default_key_material = b"activity_blocker_default_key_2024"
        
        # Crypto parameters
        self.salt_length = 32
        self.iv_length = 16
        self.hmac_length = 32
        self.iterations = 100000  # PBKDF2 iterations
        
    def _derive_key(self, password: Optional[str], salt: bytes) -> bytes:
        """Derive encryption key from password using PBKDF2."""
        if password:
            password_bytes = password.encode('utf-8')
        else:
            # Use default key material when no password is provided
            password_bytes = self.default_key_material
            
        kdf = PBKDF2HMAC(
            algorithm=hashes.SHA256(),
            length=32,  # AES-256 key length
            salt=salt,
            iterations=self.iterations,
            backend=default_backend()
        )
        return kdf.derive(password_bytes)
    
    def _encrypt_data(self, data: bytes, key: bytes) -> Tuple[bytes, bytes]:
        """Encrypt data using AES-256-CBC."""
        # Generate random IV
        iv = secrets.token_bytes(self.iv_length)
        
        # Create cipher
        cipher = Cipher(
            algorithms.AES(key),
            modes.CBC(iv),
            backend=default_backend()
        )
        encryptor = cipher.encryptor()
        
        # Pad data to block size (16 bytes for AES)
        padding_length = 16 - (len(data) % 16)
        padded_data = data + bytes([padding_length]) * padding_length
        
        # Encrypt
        ciphertext = encryptor.update(padded_data) + encryptor.finalize()
        
        return iv, ciphertext
    
    def _decrypt_data(self, iv: bytes, ciphertext: bytes, key: bytes) -> bytes:
        """Decrypt data using AES-256-CBC."""
        cipher = Cipher(
            algorithms.AES(key),
            modes.CBC(iv),
            backend=default_backend()
        )
        decryptor = cipher.decryptor()
        
        # Decrypt
        padded_data = decryptor.update(ciphertext) + decryptor.finalize()
        
        # Remove padding
        padding_length = padded_data[-1]
        data = padded_data[:-padding_length]
        
        return data
    
    def _calculate_hmac(self, data: bytes, key: bytes) -> bytes:
        """Calculate HMAC-SHA256 for data integrity."""
        return hmac.new(key, data, hashlib.sha256).digest()
    
    def _verify_hmac(self, data: bytes, expected_hmac: bytes, key: bytes) -> bool:
        """Verify HMAC for data integrity."""
        calculated_hmac = self._calculate_hmac(data, key)
        return hmac.compare_digest(calculated_hmac, expected_hmac)
    
    def save_settings(self, settings: Dict[str, Any], password: Optional[str] = None) -> bool:
        """
        Save settings to encrypted file.
        
        Args:
            settings: Dictionary of settings to save
            password: Password for encryption (if None, uses default encryption)
            
        Returns:
            True if successful, False otherwise
        """
        try:
            # Convert settings to JSON bytes
            json_data = json.dumps(settings, indent=2).encode('utf-8')
            
            # Generate salt for key derivation
            salt = secrets.token_bytes(self.salt_length)
            
            # Derive encryption key
            encryption_key = self._derive_key(password, salt)
            
            # Encrypt the JSON data
            iv, ciphertext = self._encrypt_data(json_data, encryption_key)
            
            # Calculate HMAC for integrity (over salt + iv + ciphertext)
            hmac_data = salt + iv + ciphertext
            integrity_hmac = self._calculate_hmac(hmac_data, encryption_key)
            
            # Create final file structure:
            # [4 bytes: version] [32 bytes: salt] [16 bytes: IV] [32 bytes: HMAC] [remaining: ciphertext]
            version = b'0001'  # Version 1 of the file format
            file_data = version + salt + iv + integrity_hmac + ciphertext
            
            # Encode to base64 to make it look like a data file
            encoded_data = base64.b64encode(file_data)
            
            # Write to file
            with open(self.settings_file, 'wb') as f:
                f.write(encoded_data)
            
            # Remove legacy JSON file if it exists
            if os.path.exists(self.legacy_json_file):
                try:
                    os.remove(self.legacy_json_file)
                except:
                    pass  # Don't fail if we can't remove the old file
            
            return True
            
        except Exception as e:
            print(f"Error saving encrypted settings: {e}")
            return False
    
    def load_settings(self, password: Optional[str] = None) -> Optional[Dict[str, Any]]:
        """
        Load settings from encrypted file.
        
        Args:
            password: Password for decryption (if None, uses default encryption)
            
        Returns:
            Dictionary of settings, or None if loading failed
        """
        # First, check if we need to migrate from legacy JSON format
        if not os.path.exists(self.settings_file) and os.path.exists(self.legacy_json_file):
            return self._migrate_from_json(password)
        
        if not os.path.exists(self.settings_file):
            return None
        
        try:
            # Read and decode file
            with open(self.settings_file, 'rb') as f:
                encoded_data = f.read()
            
            file_data = base64.b64decode(encoded_data)
            
            # Parse file structure
            if len(file_data) < 84:  # Minimum size: 4 + 32 + 16 + 32 = 84 bytes
                raise ValueError("Invalid file format: too short")
            
            version = file_data[:4]
            if version != b'0001':
                raise ValueError(f"Unsupported file version: {version}")
            
            salt = file_data[4:36]
            iv = file_data[36:52]
            expected_hmac = file_data[52:84]
            ciphertext = file_data[84:]
            
            # Derive decryption key
            decryption_key = self._derive_key(password, salt)
            
            # Verify HMAC integrity
            hmac_data = salt + iv + ciphertext
            if not self._verify_hmac(hmac_data, expected_hmac, decryption_key):
                # This could mean:
                # 1. Wrong password
                # 2. File has been tampered with
                # 3. Corruption
                return None
            
            # Decrypt data
            json_data = self._decrypt_data(iv, ciphertext, decryption_key)
            
            # Parse JSON
            settings = json.loads(json_data.decode('utf-8'))
            
            return settings
            
        except Exception as e:
            print(f"Error loading encrypted settings: {e}")
            return None
    
    def _migrate_from_json(self, password: Optional[str] = None) -> Optional[Dict[str, Any]]:
        """Migrate settings from legacy JSON format to encrypted format."""
        try:
            print("Migrating settings from legacy JSON format...")
            
            # Load legacy settings
            with open(self.legacy_json_file, 'r') as f:
                legacy_settings = json.load(f)
            
            # Save in new encrypted format
            if self.save_settings(legacy_settings, password):
                print("Settings migration completed successfully.")
                return legacy_settings
            else:
                print("Failed to migrate settings.")
                return None
                
        except Exception as e:
            print(f"Error migrating settings: {e}")
            return None
    
    def verify_integrity(self, password: Optional[str] = None) -> bool:
        """
        Verify that the settings file hasn't been tampered with.
        
        Args:
            password: Password for verification
            
        Returns:
            True if file is intact, False if tampered with or corrupted
        """
        try:
            settings = self.load_settings(password)
            return settings is not None
        except:
            return False
    
    def change_password(self, old_password: Optional[str], new_password: Optional[str]) -> bool:
        """
        Change the encryption password for the settings file.
        
        Args:
            old_password: Current password (None if using default encryption)
            new_password: New password (None to use default encryption)
            
        Returns:
            True if successful, False otherwise
        """
        try:
            # Load with old password
            settings = self.load_settings(old_password)
            if settings is None:
                return False
            
            # Save with new password
            return self.save_settings(settings, new_password)
            
        except Exception as e:
            print(f"Error changing password: {e}")
            return False
    
    def file_exists(self) -> bool:
        """Check if encrypted settings file exists."""
        return os.path.exists(self.settings_file)
    
    def legacy_file_exists(self) -> bool:
        """Check if legacy JSON settings file exists."""
        return os.path.exists(self.legacy_json_file)
