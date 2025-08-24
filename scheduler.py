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
HEADER_HEIGHT = 50 # Increased height for dates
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
        self.grid_rowconfigure(1, weight=1) # Change row 1 to be the one that expands

        # --- Week Navigation ---
        nav_frame = ctk.CTkFrame(self, fg_color="transparent")
        nav_frame.grid(row=0, column=0, sticky="ew", pady=5)
        nav_frame.grid_columnconfigure(1, weight=1)

        self.prev_week_button = ctk.CTkButton(nav_frame, text="<", width=30, command=self.prev_week)
        self.prev_week_button.grid(row=0, column=0, padx=10)

        self.week_label = ctk.CTkLabel(nav_frame, text="", font=ctk.CTkFont(size=16, weight="bold"))
        self.week_label.grid(row=0, column=1, sticky="ew")

        self.next_week_button = ctk.CTkButton(nav_frame, text=">", width=30, command=self.next_week)
        self.next_week_button.grid(row=0, column=2, padx=10)

        today = datetime.now().date()
        self.current_week_start = today - timedelta(days=today.weekday())
        self.update_week_label()


        # --- Create Canvas and Scrollbar in a container frame ---
        container = ctk.CTkFrame(self, fg_color="transparent")
        container.grid(row=1, column=0, sticky="nsew")
        container.grid_rowconfigure(0, weight=1)
        container.grid_columnconfigure(0, weight=1)

        self.canvas = tk.Canvas(container, bg=BG_MAIN, highlightthickness=0, bd=0)
        self.canvas.grid(row=0, column=0, sticky="nsew")

        self.scrollbar = ctk.CTkScrollbar(container, command=self.canvas.yview)
        self.scrollbar.grid(row=0, column=1, sticky="ns")
        self.canvas.configure(yscrollcommand=self.scrollbar.set)

        # --- Bind Events ---
        self.canvas.bind("<Configure>", self._on_resize)  # Redraw on window resize
        self.canvas.bind("<Button-1>", self._on_canvas_click)

        self._drawn_schedule_items = []  # To keep track of drawn items for deletion
        self._time_indicator_line = None
        self._after_id = None # To store the id of the 'after' job

        self.after(50, self._initial_draw) # Use after to ensure winfo_width is correct

    def _initial_draw(self):
        """Perform the initial drawing of the grid and schedules."""
        self._on_resize()
        self._update_time_indicator()  # Start the real-time line update loop
        # Scroll to the top of the schedule
        self.canvas.yview_moveto(0.0)


    def _on_resize(self, event=None):
        """Redraws the entire canvas when the window size changes."""
        self.canvas.delete("all")  # Clear canvas
        total_height = HEADER_HEIGHT + (HOURS_IN_DAY * HOUR_HEIGHT) + 2 # Add padding
        self.canvas.config(scrollregion=(0, 0, self.canvas.winfo_width(), total_height))
        self._draw_grid()
        self._draw_schedules()

    def _draw_grid(self):
        """Draws the day/time grid lines and labels."""
        canvas_width = self.canvas.winfo_width()
        grid_height = HEADER_HEIGHT + (HOURS_IN_DAY * HOUR_HEIGHT)

        # --- Draw Day Headers and Vertical Lines ---
        day_width = (canvas_width - LEFT_MARGIN_WIDTH) / len(DAYS)
        for i, day in enumerate(DAYS):
            x = LEFT_MARGIN_WIDTH + (i * day_width)

            # --- Date and Day Header ---
            current_date = self.current_week_start + timedelta(days=i)
            date_str = current_date.strftime("%d.%m")
            self.canvas.create_text(x + day_width / 2, HEADER_HEIGHT / 3, text=date_str, fill=TEXT_SECONDARY)
            self.canvas.create_text(x + day_width / 2, HEADER_HEIGHT * 2 / 3, text=day, fill=TEXT_SECONDARY)

            if i > 0:
                # Draw vertical line
                self.canvas.create_line(x, 0, x, grid_height, fill=BG_PANEL)

        # --- Draw Hour Labels and Horizontal Lines ---
        for hour in range(HOURS_IN_DAY):
            y = HEADER_HEIGHT + (hour * HOUR_HEIGHT)
            # Draw hour label (e.g., "09:00")
            self.canvas.create_text(LEFT_MARGIN_WIDTH / 2, y + HOUR_HEIGHT / 2, text=f"{hour:02d}:00",
                                    fill=TEXT_SECONDARY)
            # Draw horizontal line
            self.canvas.create_line(LEFT_MARGIN_WIDTH, y, canvas_width, y, fill=BG_PANEL)

        # Final horizontal line at the bottom
        self.canvas.create_line(LEFT_MARGIN_WIDTH, grid_height, canvas_width,
                                grid_height, fill=BG_PANEL)

    def _draw_schedules(self):
        """Draws all scheduled blocks from the app logic onto the canvas."""
        # Clear previously drawn schedule blocks
        for item in self._drawn_schedule_items:
            self.canvas.delete(item)
        self._drawn_schedule_items.clear()

        canvas_width = self.canvas.winfo_width()
        day_width = (canvas_width - LEFT_MARGIN_WIDTH) / len(DAYS)

        week_end_date = self.current_week_start + timedelta(days=6)

        for schedule in self.app_logic.schedules:
            try:
                # Ensure the schedule has the new date format
                schedule_date_str = schedule.get("date")
                schedule_id = schedule.get("id") # Get schedule ID
                if not schedule_date_str or not schedule_id:
                    continue
                schedule_date = datetime.strptime(schedule_date_str, "%Y-%m-%d").date()
            except (ValueError, KeyError):
                # Skip malformed or old format entries gracefully
                continue

            if self.current_week_start <= schedule_date <= week_end_date:
                app_names = schedule.get("app_names", [])
                if not app_names:
                    continue
                display_text = ", ".join(app_names)

                start_time_obj = datetime.strptime(schedule["start_time"], "%H:%M")
                end_time_obj = datetime.strptime(schedule["end_time"], "%H:%M")

                # Calculate Y coordinates based on time
                start_y = HEADER_HEIGHT + (start_time_obj.hour * HOUR_HEIGHT) + (start_time_obj.minute / 60 * HOUR_HEIGHT)
                end_y = HEADER_HEIGHT + (end_time_obj.hour * HOUR_HEIGHT) + (end_time_obj.minute / 60 * HOUR_HEIGHT)

                day_index = schedule_date.weekday()  # Monday is 0

                # Calculate X coordinates based on day
                start_x = LEFT_MARGIN_WIDTH + (day_index * day_width)
                end_x = start_x + day_width

                # Create a unique tag for this specific schedule instance
                schedule_tag = f"sid_{schedule_id}" # Use a unique prefix for the ID tag

                # Draw the block and text, and add the tags
                rect = self.canvas.create_rectangle(start_x, start_y, end_x, end_y, fill=BLOCK_COLOR,
                                                    outline=ACCENT_TEAL, width=1, tags=("schedule_block", schedule_tag))
                text = self.canvas.create_text(start_x + day_width / 2, (start_y + end_y) / 2, text=display_text,
                                               fill=BLOCK_TEXT_COLOR, width=day_width - 10, tags=("schedule_text", schedule_tag))

                self._drawn_schedule_items.extend([rect, text])

    def _on_canvas_click(self, event):
        """Handles clicks on the canvas to open the add/edit schedule dialog."""
        # Use canvas coordinates to find clicked item, accounting for scrolling
        x, y = self.canvas.canvasx(event.x), self.canvas.canvasy(event.y)
        print(f"DEBUG: Canvas click at canvas coordinates ({x:.2f}, {y:.2f})")

        # Find all items at the click position
        clicked_items = self.canvas.find_overlapping(x, y, x, y)
        print(f"DEBUG: Overlapping items found: {clicked_items}")

        if clicked_items:
            # We want to prioritize schedule blocks, which should be on top.
            # find_overlapping returns items from top to bottom of stacking order.
            for item_id in reversed(clicked_items):
                tags = self.canvas.gettags(item_id)
                print(f"DEBUG: Checking item {item_id} with tags: {tags}")
                schedule_id = None
                for tag in tags:
                    if tag.startswith("sid_"): # Look for the unique ID prefix
                        schedule_id = tag.split("_", 1)[1] # Split only once
                        break

                if schedule_id:
                    print(f"DEBUG: Found schedule ID: {schedule_id}")
                    # Find the schedule in logic and open the edit dialog
                    schedule_to_edit = next((s for s in self.app_logic.schedules if s.get("id") == schedule_id), None)

                    if schedule_to_edit:
                        print(f"DEBUG: Opening edit dialog for schedule: {schedule_to_edit}")
                        dialog = ScheduleDialog(self, self.app_logic, existing_schedule=schedule_to_edit)
                        result = dialog.get_input()
                        if result:
                            if result.get("action") == "delete":
                                self.app_logic.remove_schedule(result["id"])
                            else:
                                self.app_logic.update_schedule(result["id"], result)
                            self._draw_schedules() # Refresh view
                        return # Stop processing, we found our schedule
                    else:
                        print(f"DEBUG: WARNING - Schedule ID {schedule_id} found in canvas tags, but not in app_logic.schedules.")
        
        print("DEBUG: No schedule block clicked, proceeding to create new event.")

        # Ignore clicks in the header or margin areas
        if event.x < LEFT_MARGIN_WIDTH or y < HEADER_HEIGHT:
            print("DEBUG: Click was in header/margin area, ignoring.")
            return

        canvas_width = self.canvas.winfo_width()
        day_width = (canvas_width - LEFT_MARGIN_WIDTH) / len(DAYS)

        # --- Calculate clicked day and time ---
        day_index = int((event.x - LEFT_MARGIN_WIDTH) / day_width)
        clicked_date = self.current_week_start + timedelta(days=day_index)

        # Calculate time based on y-position
        total_minutes = int(((y - HEADER_HEIGHT) / HOUR_HEIGHT) * 60)
        hours = max(0, min(23, total_minutes // 60))
        # Round down to the nearest hour for the pre-filled time
        clicked_time = f"{hours:02d}:00"

        # --- Open Dialog to Add New Event ---
        dialog = ScheduleDialog(self, self.app_logic, prefilled_date=clicked_date, prefilled_time=clicked_time)
        result = dialog.get_input()

        if result:
            self.app_logic.add_schedule(app_names=result["app_names"], date=result["date"],
                                        start_time=result["start_time"], end_time=result["end_time"])
            self._draw_schedules()  # Redraw schedules to show the new one

    def _update_time_indicator(self):
        """Draws and updates a line indicating the current time."""
        if self._time_indicator_line:
            self.canvas.delete(self._time_indicator_line)
            self._time_indicator_line = None

        now = datetime.now()
        today = now.date()
        week_end_date = self.current_week_start + timedelta(days=6)

        # Only draw the indicator if the current date is within the displayed week
        if not (self.current_week_start <= today <= week_end_date):
            self._after_id = self.after(60000, self._update_time_indicator)
            return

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
        self._after_id = self.after(60000, self._update_time_indicator)

    def prev_week(self):
        """Navigate to the previous week."""
        self.current_week_start -= timedelta(weeks=1)
        self.update_week_label()
        self._on_resize()

    def next_week(self):
        """Navigate to the next week."""
        self.current_week_start += timedelta(weeks=1)
        self.update_week_label()
        self._on_resize()

    def update_week_label(self):
        """Updates the label showing the current week's date range."""
        start_str = self.current_week_start.strftime("%d %b %Y")
        end_date = self.current_week_start + timedelta(days=6)
        end_str = end_date.strftime("%d %b %Y")
        self.week_label.configure(text=f"{start_str} - {end_str}")

    def destroy(self):
        """Override destroy to cancel the after loop."""
        if self._after_id:
            self.after_cancel(self._after_id)
        super().destroy()