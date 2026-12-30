using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Xunit;

namespace XiaoheiPetStudio.Tests;

public sealed class StudioHeadingReadabilityTests
{
    private static readonly Color LightTextColor = Color.FromRgb(0xF5, 0xF5, 0xF7);

    [Fact]
    public void Group_headings_in_every_studio_tab_use_the_light_text_color()
    {
        RunOnStaThread(() =>
        {
            List<TextBlock> headings = FindTextBlocks(new MainWindow())
                .Where(textBlock => textBlock.FontWeight == FontWeights.SemiBold)
                .ToList();

            Assert.NotEmpty(headings);
            Assert.All(
                headings,
                heading => Assert.Equal(LightTextColor, Assert.IsType<SolidColorBrush>(heading.Foreground).Color));
        });
    }

    private static IEnumerable<TextBlock> FindTextBlocks(DependencyObject parent)
    {
        foreach (DependencyObject child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())
        {
            if (child is TextBlock textBlock)
            {
                yield return textBlock;
            }

            foreach (TextBlock descendant in FindTextBlocks(child))
            {
                yield return descendant;
            }
        }
    }

    private static void RunOnStaThread(Action action)
    {
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception exception)
            {
                failure = ExceptionDispatchInfo.Capture(exception);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failure?.Throw();
    }
}
