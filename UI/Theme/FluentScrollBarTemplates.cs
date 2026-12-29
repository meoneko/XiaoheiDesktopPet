using System.Windows.Controls;
using System.Windows.Markup;

namespace XiaoheiDesktopPet.UI.Theme;

internal static class FluentScrollBarTemplates
{
    public static Style CreateScrollBarStyle()
    {
        const string xaml = """
            <Style xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
                   xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                   TargetType="ScrollBar">
                <Setter Property="Background" Value="Transparent" />
                <Setter Property="Width" Value="8" />
                <Setter Property="MinWidth" Value="8" />
                <Setter Property="Template">
                    <Setter.Value>
                        <ControlTemplate TargetType="ScrollBar">
                            <Track x:Name="PART_Track" IsDirectionReversed="True">
                                <Track.DecreaseRepeatButton>
                                    <RepeatButton Command="ScrollBar.PageUpCommand" Focusable="False">
                                        <RepeatButton.Template>
                                            <ControlTemplate TargetType="RepeatButton">
                                                <Border Background="Transparent" />
                                            </ControlTemplate>
                                        </RepeatButton.Template>
                                    </RepeatButton>
                                </Track.DecreaseRepeatButton>
                                <Track.Thumb>
                                    <Thumb>
                                        <Thumb.Template>
                                            <ControlTemplate TargetType="Thumb">
                                                <Border Background="Transparent" Padding="1">
                                                    <Border x:Name="ThumbVisual" CornerRadius="3"
                                                            Background="{DynamicResource __THUMB__}" />
                                                </Border>
                                                <ControlTemplate.Triggers>
                                                    <Trigger Property="IsMouseOver" Value="True">
                                                        <Setter TargetName="ThumbVisual" Property="Background"
                                                                Value="{DynamicResource __HOVER__}" />
                                                    </Trigger>
                                                    <Trigger Property="IsDragging" Value="True">
                                                        <Setter TargetName="ThumbVisual" Property="Background"
                                                                Value="{DynamicResource __HOVER__}" />
                                                    </Trigger>
                                                    <DataTrigger Binding="{Binding Source={x:Static
                                                        SystemParameters.HighContrast}}" Value="True">
                                                        <Setter TargetName="ThumbVisual" Property="Background"
                                                                Value="{x:Static SystemColors.ControlTextBrush}" />
                                                    </DataTrigger>
                                                </ControlTemplate.Triggers>
                                            </ControlTemplate>
                                        </Thumb.Template>
                                    </Thumb>
                                </Track.Thumb>
                                <Track.IncreaseRepeatButton>
                                    <RepeatButton Command="ScrollBar.PageDownCommand" Focusable="False">
                                        <RepeatButton.Template>
                                            <ControlTemplate TargetType="RepeatButton">
                                                <Border Background="Transparent" />
                                            </ControlTemplate>
                                        </RepeatButton.Template>
                                    </RepeatButton>
                                </Track.IncreaseRepeatButton>
                            </Track>
                            <ControlTemplate.Triggers>
                                <Trigger Property="Orientation" Value="Horizontal">
                                    <Setter Property="Width" Value="Auto" />
                                    <Setter Property="MinWidth" Value="0" />
                                    <Setter Property="Height" Value="8" />
                                    <Setter Property="MinHeight" Value="8" />
                                    <Setter TargetName="PART_Track" Property="IsDirectionReversed" Value="False" />
                                </Trigger>
                            </ControlTemplate.Triggers>
                        </ControlTemplate>
                    </Setter.Value>
                </Setter>
            </Style>
            """;

        string resolved = xaml
            .Replace("__THUMB__", FluentThemeKeys.CardBorderStrongBrush, StringComparison.Ordinal)
            .Replace("__HOVER__", FluentThemeKeys.TextSecondaryBrush, StringComparison.Ordinal);
        return (Style)XamlReader.Parse(resolved);
    }
}
