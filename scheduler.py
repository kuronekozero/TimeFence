# FILE: scheduler.py
import customtkinter as ctk
import tkinter as tk
from datetime import datetime, timedelta
from scheduler_dialog import ScheduleDialog  # Import the new dialog

# --- Modern Style Constants (Synced with UI.py) ---
# Background Colors
BG_MAIN = "#0F0F23"          # Deep navy blue
BG_PANEL = "#1A1A2E"         # Slightly lighter navy
BG_CARD = "#16213E"          # Card background
BG_CARD_HOVER = "#1F2951"    # Card hover state

# Primary Colors
PRIMARY_BLUE = "#3B82F6"     # Modern blue
PRIMARY_BLUE_HOVER = "#2563EB"
PRIMARY_PURPLE = "#8B5CF6"    # Accent purple
PRIMARY_PURPLE_HOVER = "#7C3AED"

# Status Colors
SUCCESS_GREEN = "#10B981"     # Success/active
SUCCESS_GREEN_HOVER = "#059669"
WARNING_ORANGE = "#F59E0B"    # Warning
DANGER_RED = "#EF4444"        # Error/remove
DANGER_RED_HOVER = "#DC2626"

# Text Colors
TEXT_PRIMARY = "#F8FAFC"      # Primary text (white)
TEXT_SECONDARY = "#CBD5E1"    # Secondary text (light gray)
TEXT_MUTED = "#64748B"        # Muted text (medium gray)
TEXT_ACCENT = "#A78BFA"       # Accent text (light purple)

# Border Colors
BORDER_LIGHT = "#334155"      # Light border
BORDER_ACCENT = "#3B82F6"     # Accent border

# Schedule-specific colors
BLOCK_COLOR = "#4F46E5"       # Indigo for schedule blocks
BLOCK_COLOR_HOVER = "#4338CA" # Darker indigo for hover
BLOCK_TEXT_COLOR = "#FFFFFF"  # White text on blocks
TIME_INDICATOR_COLOR = "#EF4444"  # Red for current time line

# --- Grid Dimensions ---
HOURS_IN_DAY = 24
HEADER_HEIGHT = 50  # Normal height for dates
HOUR_HEIGHT = 40    # Normal size - not zoomed in
DAY_HEADER_WIDTH = 100
LEFT_MARGIN_WIDTH = 60  # Normal width


class SchedulerUI(ctk.CTkFrame):
    """
    A modern, visual scheduler UI with professional styling for managing application blocking schedules.
    Features a sleek design with glassmorphism-inspired elements and intuitive interactions.
    """

    def __init__(self, master, app_logic, **kwargs):
        super().__init__(master, fg_color="transparent", **kwargs)
        self.app_logic = app_logic
        self.translator = self.app_logic.translator
        
        # Modern grid layout
        self.grid_columnconfigure(0, weight=1)
        self.grid_rowconfigure(0, weight=0)  # Page header
        self.grid_rowconfigure(1, weight=0)  # Navigation
        self.grid_rowconfigure(2, weight=1)  # Calendar content

        # --- Enhanced Typography System ---
        self.font_title = ctk.CTkFont(family="Segoe UI", size=24, weight="bold")
        self.font_heading = ctk.CTkFont(family="Segoe UI", size=18, weight="bold")
        self.font_subheading = ctk.CTkFont(family="Segoe UI", size=16, weight="bold")
        self.font_body = ctk.CTkFont(family="Segoe UI", size=14, weight="normal")
        self.font_body_medium = ctk.CTkFont(family="Segoe UI", size=13, weight="normal")
        self.font_small = ctk.CTkFont(family="Segoe UI", size=12, weight="normal")
        self.font_button = ctk.CTkFont(family="Segoe UI", size=14, weight="bold")
        self.font_nav = ctk.CTkFont(family="Segoe UI", size=15, weight="bold")

        # Initialize date tracking
        today = datetime.now().date()
        self.current_week_start = today - timedelta(days=today.weekday())

        # --- Create Modern UI Layout ---
        self._create_page_header()
        self._create_modern_navigation()
        self._create_calendar_container()

    def _create_page_header(self):
        """Creates a compact page header."""
        header_frame = ctk.CTkFrame(self, fg_color="transparent")
        header_frame.grid(row=0, column=0, sticky="ew", padx=24, pady=(20, 12))
        header_frame.grid_columnconfigure(0, weight=1)
        
        title_label = ctk.CTkLabel(header_frame, text=self.translator.translate("scheduler_title"),
                                  font=self.font_heading, text_color=TEXT_PRIMARY)
        title_label.grid(row=0, column=0, sticky="w")

    def _create_modern_navigation(self):
        """Creates compact week navigation controls."""
        nav_container = ctk.CTkFrame(self, fg_color=BG_CARD, corner_radius=12, 
                                    border_width=1, border_color=BORDER_LIGHT)
        nav_container.grid(row=1, column=0, sticky="ew", padx=24, pady=(0, 12))
        nav_container.grid_columnconfigure(1, weight=1)

        # Previous week button
        self.prev_week_button = ctk.CTkButton(
            nav_container, text=self.translator.translate("scheduler_prev_week"), width=100,
            command=self.prev_week,
            font=self.font_body,
            fg_color=PRIMARY_PURPLE,
            hover_color=PRIMARY_PURPLE_HOVER,
            corner_radius=8,
            height=32
        )
        self.prev_week_button.grid(row=0, column=0, padx=16, pady=12)

        # Week display - more compact
        self.week_label = ctk.CTkLabel(nav_container, text="",
                                      font=self.font_subheading, text_color=TEXT_PRIMARY)
        self.week_label.grid(row=0, column=1, pady=12)

        # Next week button
        self.next_week_button = ctk.CTkButton(
            nav_container, text=self.translator.translate("scheduler_next_week"), width=100,
            command=self.next_week,
            font=self.font_body,
            fg_color=PRIMARY_PURPLE,
            hover_color=PRIMARY_PURPLE_HOVER,
            corner_radius=8,
            height=32
        )
        self.next_week_button.grid(row=0, column=2, padx=16, pady=12)

        # Update the week label
        self.update_week_label()

    def _create_calendar_container(self):
        """Creates the main calendar container maximizing chart space."""
        # Calendar container - maximized for chart
        calendar_container = ctk.CTkFrame(self, fg_color=BG_CARD, corner_radius=12,
                                         border_width=1, border_color=BORDER_LIGHT)
        calendar_container.grid(row=2, column=0, sticky="nsew", padx=24, pady=(0, 20))
        calendar_container.grid_rowconfigure(1, weight=1)  # Chart area expands
        calendar_container.grid_columnconfigure(0, weight=1)

        # Instructions at the top - minimal space
        instructions_label = ctk.CTkLabel(calendar_container, 
                                         text=self.translator.translate("scheduler_instructions"),
                                         font=self.font_body_medium, text_color=TEXT_SECONDARY)
        instructions_label.grid(row=0, column=0, sticky="ew", padx=16, pady=(16, 8))

        # Canvas container with scrollbar - fills ALL remaining space
        canvas_container = ctk.CTkFrame(calendar_container, fg_color="transparent")
        canvas_container.grid(row=1, column=0, sticky="nsew", padx=16, pady=(0, 16))
        canvas_container.grid_rowconfigure(0, weight=1)
        canvas_container.grid_columnconfigure(0, weight=1)

        # Create canvas with modern styling
        self.canvas = tk.Canvas(canvas_container, bg=BG_MAIN, highlightthickness=0, bd=0,
                               relief="flat", borderwidth=0)
        self.canvas.grid(row=0, column=0, sticky="nsew")

        # Modern scrollbar
        self.scrollbar = ctk.CTkScrollbar(canvas_container, command=self.canvas.yview,
                                         button_color=PRIMARY_BLUE,
                                         button_hover_color=PRIMARY_BLUE_HOVER)
        self.scrollbar.grid(row=0, column=1, sticky="ns", padx=(8, 0))
        self.canvas.configure(yscrollcommand=self.scrollbar.set)

        # --- Bind Events ---
        self.canvas.bind("<Configure>", self._on_resize)  # Redraw on window resize
        self.canvas.bind("<Button-1>", self._on_canvas_click)
        self.canvas.bind("<MouseWheel>", self._on_mousewheel)  # Mouse wheel support

        self._drawn_schedule_items = []  # To keep track of drawn items for deletion
        self._time_indicator_line = None
        self._after_id = None  # To store the id of the 'after' job

        self.after(50, self._initial_draw)  # Use after to ensure winfo_width is correct

    def _on_mousewheel(self, event):
        """Handle mouse wheel scrolling."""
        self.canvas.yview_scroll(int(-1 * (event.delta / 120)), "units")

    def _initial_draw(self):
        """Perform the initial drawing of the grid and schedules."""
        self._on_resize()
        # Force immediate time indicator draw (don't wait for timer)
        self.after(100, self._update_time_indicator)  # Slight delay to ensure canvas is ready
        # Scroll to the top of the schedule
        self.canvas.yview_moveto(0.0)


    def _on_resize(self, event=None):
        """Redraws the entire canvas when the window size changes."""
        self.canvas.delete("all")  # Clear canvas
        total_height = HEADER_HEIGHT + (HOURS_IN_DAY * HOUR_HEIGHT) + 2 # Add padding
        self.canvas.config(scrollregion=(0, 0, self.canvas.winfo_width(), total_height))
        self._draw_grid()
        self._draw_schedules()
        # Ensure time indicator is redrawn after resize
        self.after(50, self._draw_time_indicator_immediate)

    def _draw_grid(self):
        """Draws the modern day/time grid with enhanced styling."""
        canvas_width = self.canvas.winfo_width()
        grid_height = HEADER_HEIGHT + (HOURS_IN_DAY * HOUR_HEIGHT)

        # --- Draw Day Headers with Modern Styling ---
        day_width = (canvas_width - LEFT_MARGIN_WIDTH) / 7
        
        # Header background
        self.canvas.create_rectangle(LEFT_MARGIN_WIDTH, 0, canvas_width, HEADER_HEIGHT, 
                                   fill=BG_PANEL, outline="")
        
        days_keys = ["day_mon", "day_tue", "day_wed", "day_thu", "day_fri", "day_sat", "day_sun"]
        for i, day_key in enumerate(days_keys):
            day = self.translator.translate(day_key)
            x = LEFT_MARGIN_WIDTH + (i * day_width)

            # Get current date for this day
            current_date = self.current_week_start + timedelta(days=i)
            date_str = current_date.strftime("%d")
            
            month_keys = ["month_jan_short", "month_feb_short", "month_mar_short", "month_apr_short", "month_may_short", "month_jun_short", "month_jul_short", "month_aug_short", "month_sep_short", "month_oct_short", "month_nov_short", "month_dec_short"]
            month_key = month_keys[current_date.month - 1]
            month_str = self.translator.translate(month_key)
            
            # Highlight today
            is_today = current_date == datetime.now().date()
            day_color = TEXT_ACCENT if is_today else TEXT_PRIMARY
            date_color = TEXT_ACCENT if is_today else TEXT_SECONDARY
            
            # Day name (larger)
            self.canvas.create_text(x + day_width / 2, HEADER_HEIGHT / 3, 
                                  text=day, fill=day_color, 
                                  font=("Segoe UI", 14, "bold"))
            
            # Date and month (smaller)
            self.canvas.create_text(x + day_width / 2, HEADER_HEIGHT * 2 / 3, 
                                  text=f"{date_str} {month_str}", fill=date_color,
                                  font=("Segoe UI", 11))

            # Vertical separator lines
            if i > 0:
                self.canvas.create_line(x, 0, x, grid_height, fill=BORDER_LIGHT, width=1)

        # --- Draw Hour Labels and Horizontal Lines ---
        for hour in range(HOURS_IN_DAY):
            y = HEADER_HEIGHT + (hour * HOUR_HEIGHT)
            
            # Alternate row backgrounds for better readability
            if hour % 2 == 0:
                self.canvas.create_rectangle(LEFT_MARGIN_WIDTH, y, canvas_width, y + HOUR_HEIGHT,
                                           fill=BG_PANEL, outline="")
            
            # Hour label with modern styling - highlight current hour
            current_hour = datetime.now().hour
            is_current_hour = (hour == current_hour)
            time_color = TEXT_ACCENT if is_current_hour else TEXT_MUTED
            self.canvas.create_text(LEFT_MARGIN_WIDTH / 2, y + HOUR_HEIGHT / 2, 
                                  text=f"{hour:02d}:00", fill=time_color,
                                  font=("Segoe UI", 10, "bold" if is_current_hour else "normal"))
            
            # Horizontal grid lines
            line_color = BORDER_LIGHT if hour % 6 == 0 else BG_CARD  # Stronger lines every 6 hours
            line_width = 2 if hour % 6 == 0 else 1
            self.canvas.create_line(LEFT_MARGIN_WIDTH, y, canvas_width, y, 
                                  fill=line_color, width=line_width)

        # Final border
        self.canvas.create_line(LEFT_MARGIN_WIDTH, grid_height, canvas_width, grid_height, 
                              fill=BORDER_LIGHT, width=2)

    def _draw_schedules(self):
        """Draws all scheduled blocks from the app logic onto the canvas."""
        # Clear previously drawn schedule blocks
        for item in self._drawn_schedule_items:
            self.canvas.delete(item)
        self._drawn_schedule_items.clear()

        canvas_width = self.canvas.winfo_width()
        day_width = (canvas_width - LEFT_MARGIN_WIDTH) / 7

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
                schedule_tag = f"sid_{schedule_id}"  # Use a unique prefix for the ID tag

                # Modern schedule block styling with rounded appearance
                block_padding = 4
                
                # Draw shadow effect (offset background)
                shadow_rect = self.canvas.create_rectangle(
                    start_x + block_padding + 2, start_y + 2, 
                    end_x - block_padding + 2, end_y + 2, 
                    fill="#0A0A15", outline="", tags=("schedule_shadow", schedule_tag)
                )
                
                # Main schedule block with gradient-like effect
                main_rect = self.canvas.create_rectangle(
                    start_x + block_padding, start_y, 
                    end_x - block_padding, end_y, 
                    fill=BLOCK_COLOR, outline=PRIMARY_BLUE, width=2, 
                    tags=("schedule_block", schedule_tag)
                )
                
                # Top highlight for 3D effect
                highlight_rect = self.canvas.create_rectangle(
                    start_x + block_padding + 2, start_y + 2,
                    end_x - block_padding - 2, start_y + 8,
                    fill="#6366F1", outline="", tags=("schedule_highlight", schedule_tag)
                )
                
                # Calculate block dimensions for text sizing
                block_height = end_y - start_y
                block_width = end_x - start_x - (2 * block_padding)
                text_x = start_x + day_width / 2
                
                # Adaptive font sizing based on block height
                if block_height < 60:
                    app_font_size = 9
                    time_font_size = 8
                elif block_height < 100:
                    app_font_size = 10
                    time_font_size = 8
                else:
                    app_font_size = 11
                    time_font_size = 9
                
                # Truncate app name if too long
                max_chars = max(8, int(block_width / 8))  # Adaptive to block width
                if len(display_text) > max_chars:
                    display_text = display_text[:max_chars-3] + "..."
                
                # Position text elements with proper spacing
                app_text_y = start_y + block_height * 0.4
                time_text_y = start_y + block_height * 0.7
                
                # Add recurring indicator to display text if it's a recurring event
                is_recurring = schedule.get("is_recurring", False)
                if is_recurring:
                    display_text = f"🔄 {display_text}"
                
                # App name text (no background rectangle - cleaner look)
                main_text = self.canvas.create_text(
                    text_x, app_text_y, text=display_text,
                    fill=BLOCK_TEXT_COLOR, width=block_width - 10,
                    font=("Segoe UI", app_font_size, "bold"), justify="center",
                    tags=("schedule_text", schedule_tag)
                )
                
                # Time range text with better visibility
                time_range = f"{schedule['start_time']}-{schedule['end_time']}"
                time_text = self.canvas.create_text(
                    text_x, time_text_y, text=time_range,
                    fill="#E2E8F0", font=("Segoe UI", time_font_size, "normal"),  # Lighter color for contrast
                    tags=("schedule_time", schedule_tag)
                )

                self._drawn_schedule_items.extend([shadow_rect, main_rect, highlight_rect, main_text, time_text])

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
                        dialog = ScheduleDialog(self, self.app_logic, existing_schedule=schedule_to_edit, translator=self.translator)
                        result = dialog.get_input()
                        if result:
                            if result.get("action") == "delete":
                                self.app_logic.remove_schedule(result["id"])
                            elif result.get("action") == "delete_single":
                                self.app_logic.remove_single_recurring_schedule(result["id"])
                            elif result.get("action") == "delete_all":
                                self.app_logic.remove_all_recurring_schedules(result["recurring_group_id"])
                            else:
                                self.app_logic.update_schedule(result["id"], result)
                            self._on_resize() # Full refresh to prevent glitches
                        else:
                            self._on_resize() # Refresh even if cancelled to fix any glitches
                        return # Stop processing, we found our schedule
                    else:
                        print(f"DEBUG: WARNING - Schedule ID {schedule_id} found in canvas tags, but not in app_logic.schedules.")
        
        print("DEBUG: No schedule block clicked, proceeding to create new event.")

        # Ignore clicks in the header or margin areas
        if event.x < LEFT_MARGIN_WIDTH or y < HEADER_HEIGHT:
            print("DEBUG: Click was in header/margin area, ignoring.")
            return

        canvas_width = self.canvas.winfo_width()
        day_width = (canvas_width - LEFT_MARGIN_WIDTH) / 7

        # --- Calculate clicked day and time ---
        day_index = int((event.x - LEFT_MARGIN_WIDTH) / day_width)
        clicked_date = self.current_week_start + timedelta(days=day_index)

        # Calculate time based on y-position
        total_minutes = int(((y - HEADER_HEIGHT) / HOUR_HEIGHT) * 60)
        hours = max(0, min(23, total_minutes // 60))
        # Round down to the nearest hour for the pre-filled time
        clicked_time = f"{hours:02d}:00"

        # --- Open Dialog to Add New Event ---
        dialog = ScheduleDialog(self, self.app_logic, prefilled_date=clicked_date, prefilled_time=clicked_time, translator=self.translator)
        result = dialog.get_input()

        if result:
            self.app_logic.add_schedule(
                app_names=result["app_names"], 
                date=result["date"],
                start_time=result["start_time"], 
                end_time=result["end_time"],
                is_recurring=result.get("is_recurring", False),
                repeat_everyday=result.get("repeat_everyday", False),
                repeat_days=result.get("repeat_days", []),
                recurring_group_id=result.get("recurring_group_id")
            )
            self._on_resize()  # Full refresh to prevent glitches
        else:
            self._on_resize()  # Refresh even if cancelled to fix any glitches

    def _draw_time_indicator_immediate(self):
        """Draws the time indicator immediately without scheduling next update."""
        # Clean up all time indicator elements to prevent duplication
        self.canvas.delete("time_indicator")  # Delete by tag to catch all elements

        now = datetime.now()
        today = now.date()
        week_end_date = self.current_week_start + timedelta(days=6)

        # Only draw the indicator if the current date is within the displayed week
        if not (self.current_week_start <= today <= week_end_date):
            return

        day_index = now.weekday()  # Monday is 0, Sunday is 6

        # Calculate Y position based on current time
        minutes_into_day = now.hour * 60 + now.minute
        y_pos = HEADER_HEIGHT + (minutes_into_day / (24 * 60)) * (HOURS_IN_DAY * HOUR_HEIGHT)

        # Calculate X positions for the line to span the current day's column
        canvas_width = self.canvas.winfo_width()
        day_width = (canvas_width - LEFT_MARGIN_WIDTH) / 7
        start_x = LEFT_MARGIN_WIDTH + (day_index * day_width)
        end_x = start_x + day_width

        # Draw the modern time indicator line with enhanced styling
        # Shadow line
        shadow_line = self.canvas.create_line(start_x, y_pos + 1, end_x, y_pos + 1, 
                                            fill="#000000", width=3, tags="time_indicator")
        # Main line
        main_line = self.canvas.create_line(start_x, y_pos, end_x, y_pos, 
                                          fill=TIME_INDICATOR_COLOR, width=3, tags="time_indicator")
        # Time indicator dot
        current_time_str = datetime.now().strftime("%H:%M")
        time_dot = self.canvas.create_oval(start_x - 6, y_pos - 6, start_x + 6, y_pos + 6,
                                         fill=TIME_INDICATOR_COLOR, outline=TEXT_PRIMARY, width=2,
                                         tags="time_indicator")
        # Time label
        time_label = self.canvas.create_text(start_x + 20, y_pos - 12, text=current_time_str,
                                           fill=TIME_INDICATOR_COLOR, font=("Segoe UI", 10, "bold"),
                                           tags="time_indicator")

    def _update_time_indicator(self):
        """Draws and updates a line indicating the current time."""
        # Draw the time indicator immediately
        self._draw_time_indicator_immediate()
        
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