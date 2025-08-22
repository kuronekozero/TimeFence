import customtkinter as ctk
import datetime

class ActivitiesUI(ctk.CTkFrame):
    def __init__(self, master, **kwargs):
        super().__init__(master, **kwargs)

        self.grid_columnconfigure(0, weight=1)
        self.grid_rowconfigure(0, weight=1) # Row for textbox, expanding
        self.grid_rowconfigure(1, weight=0) # Row for button, not expanding

        self.textbox = ctk.CTkTextbox(self, wrap="word", fg_color="#1E1E1E",
                                        text_color="#EAEAEA", font=("Consolas", 12))
        self.textbox.grid(row=0, column=0, sticky="nsew", padx=10, pady=(10, 5))
        self.textbox.insert("end", "### Real-time Activity Log ###\n")
        self.textbox.configure(state="disabled") # Make textbox read-only

        # Clear All Button - Moved to bottom, smaller, less bright
        self.clear_button = ctk.CTkButton(self, text="Clear All", command=self._clear_all_activities,
                                          width=100, height=30, # Smaller size
                                          font=("Arial", 12), # Smaller font
                                          fg_color="#2C2C2C", hover_color="#404040", # Less bright colors
                                          text_color="#EAEAEA")
        self.clear_button.grid(row=1, column=0, sticky="s", padx=10, pady=(5, 10)) # sticky="s" to anchor to bottom

    def _clear_all_activities(self):
        self.textbox.configure(state="normal")
        self.textbox.delete("1.0", "end") # Clear all text
        self.textbox.insert("end", "### Real-time Activity Log ###\n")
        self.textbox.configure(state="disabled")

    def add_activity_entry(self, activity_message: str):
        timestamp = datetime.datetime.now().strftime("%Y-%m-%d %H:%M:%S")
        # Add a separator before each new entry for better distinction
        separator = "----------------------------------------------------\n"
        entry = f"{separator}[{timestamp}] {activity_message}\n"

        self.textbox.configure(state="normal") # Enable editing
        self.textbox.insert("end", entry)
        self.textbox.see("end") # Scroll to the end
        self.textbox.configure(state="disabled") # Disable editing
