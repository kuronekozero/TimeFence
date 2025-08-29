import json
import os
from resource_utils import get_language_file

class Translator:
    def __init__(self, language='en'):
        self.language = language
        self.translations = {}
        self.load_language(language)

    def load_language(self, language):
        self.language = language
        # Use resource utility to get correct path for both dev and .exe
        lang_file = get_language_file(self.language)
        
        # Fallback to English if requested language not found
        fallback_file = get_language_file('en')

        try:
            with open(lang_file, "r", encoding="utf-8") as f:
                self.translations = json.load(f)
        except FileNotFoundError:
            print(f"Language file not found: {lang_file}. Falling back to English.")
            if self.language != 'en':
                try:
                    with open(fallback_file, "r", encoding="utf-8") as f:
                        self.translations = json.load(f)
                except (FileNotFoundError, json.JSONDecodeError):
                    self.translations = {} # No translations available if fallback fails
            else:
                self.translations = {} # No translations available
        except json.JSONDecodeError:
            print(f"Error decoding language file: {lang_file}")
            self.translations = {}

    def translate(self, key, **kwargs):
        translation = self.translations.get(key, key)
        if kwargs:
            try:
                return translation.format(**kwargs)
            except KeyError:
                # In case keys in string don't match kwargs
                return translation
        return translation

    def set_language(self, language):
        self.load_language(language)
