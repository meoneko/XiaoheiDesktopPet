using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;

namespace XiaoheiDesktopPet.Tests;

internal static class SettingsWindowTree
{
    public static T Named<T>(DependencyObject root, string name)
        where T : DependencyObject
        => Descendants(root).OfType<T>().Single(element => AutomationProperties.GetName(element) == name);

    public static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        foreach (DependencyObject child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            yield return child;
            foreach (DependencyObject descendant in Descendants(child))
            {
                yield return descendant;
            }
        }
    }
}
