using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace ActivityBlocker.WinUI.Controls;

/// <summary>
/// Dismisses focus from editable text inputs (e.g., time/numeric TextBoxes) when the user clicks
/// on non-editable surfaces such as cards, headers, labels, or empty page background.
/// </summary>
public static class FocusDismissHelper
{
    public static void Attach(UIElement root, Control focusSink)
    {
        root.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, args) =>
        {
            TryDismissInputFocus(root, focusSink, args.OriginalSource as DependencyObject);
        }), true);
    }

    private static void TryDismissInputFocus(UIElement root, Control focusSink, DependencyObject? originalSource)
    {
        if (root.XamlRoot is not { } xamlRoot)
        {
            return;
        }

        if (FocusManager.GetFocusedElement(xamlRoot) is not Control focusedInput || !IsEditableInput(focusedInput))
        {
            return;
        }

        if (ShouldPreserveFocus(originalSource, focusedInput))
        {
            return;
        }

        var prevTabStop = focusSink.IsTabStop;
        focusSink.IsTabStop = true;
        try
        {
            focusSink.Focus(FocusState.Programmatic);
        }
        finally
        {
            focusSink.IsTabStop = prevTabStop;
        }
    }

    private static bool IsEditableInput(Control control) =>
        control is TextBox or PasswordBox or RichEditBox;

    private static bool ShouldPreserveFocus(DependencyObject? source, Control focusedInput)
    {
        var current = source;
        while (current is not null)
        {
            if (ReferenceEquals(current, focusedInput))
            {
                return true;
            }

            if (current is TextBox or PasswordBox or RichEditBox or
                ComboBox or AutoSuggestBox or
                DatePicker or TimePicker or CalendarDatePicker or
                ButtonBase or ToggleSwitch or Slider or
                SelectorItem or ScrollBar)
            {
                return true;
            }

            current = VisualTreeHelper.GetParent(current);
        }

        return false;
    }
}
