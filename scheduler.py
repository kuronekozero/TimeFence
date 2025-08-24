# FILE: scheduler.py
import customtkinter as ctk
import tkinter as tk
from datetime import datetime, timedelta
from scheduler_dialog import ScheduleDialog  # Import the new dialog

# --- Style & Layout Constants ---
BG_PANEL = "#2C2C2C"
BG_MAIN = "#1E1E1E"
TEXT_SECONDARY = "#A0A0A0"
ACCENT_TEAL = "#00BFA6"
ACCENT_RED = "#D32F2F"
BLOCK_COLOR = "#00796B"  # A darker teal for schedule blocks
BLOCK_TEXT_COLOR = "#FFFFFF"

# --- Grid Dimensions ---
DAYS = ["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"]
HOURS_IN_DAY = 24
HEADER_HEIGHT = 30
HOUR_HEIGHT = 40
DAY_HEADER_WIDTH = 100
LEFT_MARGIN_WIDTH = 60


class SchedulerUI(ctk.CTkFrame):
    """
    A visual scheduler UI using a Tkinter Canvas to display a grid of days and times.
    """

    def __init__(self, master, app_logic, **kwargs):
        super().__init__(master, fg_color="transparent", **kwargs)
        self.app_logic = app_logic
        self.grid_columnconfigure(0, weight=1)
        self.grid_rowconfigure(0, weight=1)

        # --- Create Canvas ---
        self.canvas = tk.Canvas(self, bg=BG_MAIN, highlightthickness=0, bd=0)
        self.canvas.grid(row=0, column=0, sticky="nsew")

        # --- Bind Events ---
        self.canvas.bind("<Configure>", self._on_resize)  # Redraw on window resize
        self.canvas.bind("<Button-1>", self._on_canvas_click)

        self._drawn_schedule_items = []  # To keep track of drawn items for deletion
        self._time_indicator_line = None

        self._update_time_indicator()  # Start the real-time line update loop

    def _on_resize(self, event=None):
        """Redraws the entire canvas when the window size changes."""
        self.canvas.delete("all")  # Clear canvas
        self._draw_grid()
        self._draw_schedules()

    def _draw_grid(self):
        """Draws the day/time grid lines and labels."""
        canvas_width = self.canvas.winfo_width()
        canvas_height = self.canvas.winfo_height()

        # --- Draw Day Headers and Vertical Lines ---
        day_width = (canvas_width - LEFT_MARGIN_WIDTH) / len(DAYS)
        for i, day in enumerate(DAYS):
            x = LEFT_MARGIN_WIDTH + (i * day_width)
            # Draw header text
            self.canvas.create_text(x + day_width / 2, HEADER_HEIGHT / 2, text=day, fill=TEXT_SECONDARY)
            if i > 0:
                # Draw vertical line
                self.canvas.create_line(x, 0, x, canvas_height, fill=BG_PANEL)

        # --- Draw Hour Labels and Horizontal Lines ---
        for hour in range(HOURS_IN_DAY):
            y = HEADER_HEIGHT + (hour * HOUR_HEIGHT)
            # Draw hour label (e.g., "09:00")
            self.canvas.create_text(LEFT_MARGIN_WIDTH / 2, y + HOUR_HEIGHT / 2, text=f"{hour:02d}:00",
                                    fill=TEXT_SECONDARY)
            # Draw horizontal line
            self.canvas.create_line(LEFT_MARGIN_WIDTH, y, canvas_width, y, fill=BG_PANEL)

        # Final horizontal line at the bottom
        self.canvas.create_line(LEFT_MARGIN_WIDTH, HEADER_HEIGHT + HOURS_IN_DAY * HOUR_HEIGHT, canvas_width,
                                HEADER_HEIGHT + HOURS_IN_DAY * HOUR_HEIGHT, fill=BG_PANEL)

    def _draw_schedules(self):
        """Draws all scheduled blocks from the app logic onto the canvas."""
        # Clear previously drawn schedule blocks
        for item in self._drawn_schedule_items:
            self.canvas.delete(item)
        self._drawn_schedule_items.clear()

        canvas_width = self.canvas.winfo_width()
        day_width = (canvas_width - LEFT_MARGIN_WIDTH) / len(DAYS)

        for schedule in self.app_logic.schedules:
            app_name = schedule["app_name"]
            start_time_obj = datetime.strptime(schedule["start_time"], "%H:%M")
            end_time_obj = datetime.strptime(schedule["end_time"], "%H:%M")

            # Calculate Y coordinates based on time
            start_y = HEADER_HEIGHT + (start_time_obj.hour * HOUR_HEIGHT) + (start_time_obj.minute / 60 * HOUR_HEIGHT)
            end_y = HEADER_HEIGHT + (end_time_obj.hour * HOUR_HEIGHT) + (end_time_obj.minute / 60 * HOUR_HEIGHT)

            for day_str in schedule["days"]:
                if day_str in DAYS:
                    day_index = DAYS.index(day_str)

                    # Calculate X coordinates based on day
                    start_x = LEFT_MARGIN_WIDTH + (day_index * day_width)
                    end_x = start_x + day_width

                    # Draw the block and text
                    rect = self.canvas.create_rectangle(start_x, start_y, end_x, end_y, fill=BLOCK_COLOR,
                                                        outline=ACCENT_TEAL, width=1)
                    text = self.canvas.create_text(start_x + day_width / 2, (start_y + end_y) / 2, text=app_name,
                                                   fill=BLOCK_TEXT_COLOR, width=day_width - 10)

                    self._drawn_schedule_items.extend([rect, text])

    def _on_canvas_click(self, event):
        """Handles clicks on the canvas to open the add schedule dialog."""
        # Ignore clicks in the header or margin areas
        if event.x < LEFT_MARGIN_WIDTH or event.y < HEADER_HEIGHT:
            return

        canvas_width = self.canvas.winfo_width()
        day_width = (canvas_width - LEFT_MARGIN_WIDTH) / len(DAYS)

        # --- Calculate clicked day and time ---
        day_index = int((event.x - LEFT_MARGIN_WIDTH) / day_width)
        clicked_day = DAYS[day_index]

        # Calculate time based on y-position
        total_minutes = int(((event.y - HEADER_HEIGHT) / HOUR_HEIGHT) * 60)
        hours = total_minutes // 60
        minutes = total_minutes % 60
        clicked_time = f"{hours:02d}:{minutes:02d}"

        # --- Open Dialog ---
        dialog = ScheduleDialog(self, self.app_logic, prefilled_day=clicked_day, prefilled_time=clicked_time)
        result = dialog.get_input()

        if result:
            self.app_logic.add_schedule(**result)
            self._draw_schedules()  # Redraw schedules to show the new one

    def _update_time_indicator(self):
        """Draws and updates a line indicating the current time."""
        if self._time_indicator_line:
            self.canvas.delete(self._time_indicator_line)

        now = datetime.now()
        day_index = now.weekday()  # Monday is 0, Sunday is 6

        # Calculate Y position based on current time
        minutes_into_day = now.hour * 60 + now.minute
        y_pos = HEADER_HEIGHT + (minutes_into_day / (24 * 60)) * (HOURS_IN_DAY * HOUR_HEIGHT)

        # Calculate X positions for the line to span the current day's column
        canvas_width = self.canvas.winfo_width()
        day_width = (canvas_width - LEFT_MARGIN_WIDTH) / len(DAYS)
        start_x = LEFT_MARGIN_WIDTH + (day_index * day_width)
        end_x = start_x + day_width

        # Draw the line
        self._time_indicator_line = self.canvas.create_line(start_x, y_pos, end_x, y_pos, fill=ACCENT_RED, width=2)

        # Schedule the next update in 60 seconds
        self.after(60000, self._update_time_indicator)