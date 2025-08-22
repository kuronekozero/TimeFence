import customtkinter as ctk

class StatisticsUI(ctk.CTkFrame):
    def __init__(self, master, **kwargs):
        super().__init__(master, **kwargs)
        # Add a placeholder label for now
        label = ctk.CTkLabel(self, text="Statistics View Content", font=("Arial", 24))
        label.pack(expand=True, fill="both", padx=20, pady=20)
