using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using XiaoheiDesktopPet.Theme;

namespace XiaoheiDesktopPet.SettingsUi;

internal sealed class SettingsSearchNavigator
{
    private const double HighlightBorderThickness = 2;
    private const int HighlightDurationMs = 1200;

    private DispatcherTimer? _highlightTimer;

    public void Navigate(SettingsSidebar sidebar, SettingsSearchEntry entry)
    {
        sidebar.Select(entry.Category);
        FrameworkElement? target = entry.ResolveTarget();
        if (target == null)
        {
            return;
        }

        Expander? expander = entry.ResolveExpander?.Invoke()
            ?? (target as Expander)
            ?? FindAncestorExpander(target);
        if (expander != null && !expander.IsExpanded)
        {
            expander.IsExpanded = true;
        }

        target.UpdateLayout();
        target.BringIntoView();
        FocusTarget(target);
        HighlightTarget(target);
    }

    public static FrameworkElement FindSectionTarget(FrameworkElement page, string label)
    {
        FrameworkElement? match = FindNamedOrHeaderedElement(page, label);
        return match ?? page;
    }

    private static FrameworkElement? FindNamedOrHeaderedElement(DependencyObject root, string label)
    {
        foreach (DependencyObject child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            if (child is GroupBox box && Equals(box.Header, label))
            {
                return box;
            }

            if (child is FrameworkElement element && AutomationProperties.GetName(element) == label)
            {
                return element;
            }

            FrameworkElement? nested = FindNamedOrHeaderedElement(child, label);
            if (nested != null)
            {
                return nested;
            }
        }

        return null;
    }

    private static Expander? FindAncestorExpander(DependencyObject element)
    {
        DependencyObject? current = LogicalTreeHelper.GetParent(element);
        while (current != null)
        {
            if (current is Expander expander)
            {
                return expander;
            }

            current = LogicalTreeHelper.GetParent(current);
        }

        return null;
    }

    private static void FocusTarget(FrameworkElement target)
    {
        Control? toFocus = target is Control control && control.Focusable && control.IsTabStop
            ? control
            : FindFirstFocusableControl(target);
        if (toFocus == null)
        {
            target.Focusable = true;
            if (!target.Focus())
            {
                FocusManager.SetFocusedElement(FocusManager.GetFocusScope(target), target);
            }

            return;
        }

        if (!toFocus.Focus())
        {
            FocusManager.SetFocusedElement(FocusManager.GetFocusScope(toFocus), toFocus);
        }
    }

    private static Control? FindFirstFocusableControl(DependencyObject root)
    {
        foreach (DependencyObject child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            if (child is Control control
                && control.Focusable
                && control.IsTabStop
                && control.Visibility == Visibility.Visible
                && control.IsEnabled)
            {
                return control;
            }

            Control? nested = FindFirstFocusableControl(child);
            if (nested != null)
            {
                return nested;
            }
        }

        return null;
    }

    private void HighlightTarget(FrameworkElement target)
    {
        (DependencyProperty brushProp, DependencyProperty thicknessProp)? properties = target switch
        {
            Control => (Control.BorderBrushProperty, Control.BorderThicknessProperty),
            Border => (Border.BorderBrushProperty, Border.BorderThicknessProperty),
            _ => null
        };
        if (properties is not (DependencyProperty brushProp, DependencyProperty thicknessProp))
        {
            return;
        }

        _highlightTimer?.Stop();
        object? previousBrush = target.ReadLocalValue(brushProp);
        object? previousThickness = target.ReadLocalValue(thicknessProp);
        target.SetResourceReference(brushProp, FluentThemeKeys.AccentBrush);
        target.SetValue(thicknessProp, new Thickness(HighlightBorderThickness));

        _highlightTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(HighlightDurationMs) };
        _highlightTimer.Tick += (_, _) =>
        {
            _highlightTimer?.Stop();
            RestoreProperty(target, brushProp, previousBrush);
            RestoreProperty(target, thicknessProp, previousThickness);
        };
        _highlightTimer.Start();
    }

    private static void RestoreProperty(DependencyObject target, DependencyProperty property, object? localValue)
    {
        if (localValue == DependencyProperty.UnsetValue)
        {
            target.ClearValue(property);
        }
        else
        {
            target.SetValue(property, localValue);
        }
    }
}
