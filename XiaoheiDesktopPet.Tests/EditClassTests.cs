using XiaoheiDesktopPet.Services;
using Xunit;

namespace XiaoheiDesktopPet.Tests;

public sealed class EditClassTests
{
    [Theory]
    [InlineData("Edit", true)]
    [InlineData("EDIT", true)]
    [InlineData("RichEdit20W", true)]
    [InlineData("RICHEDIT50W", true)]
    [InlineData("WindowsForms10.EDIT.app.0.2bf8098_r3_ad1", true)]
    [InlineData("WindowsForms10.RichEdit20W.app.0.2bf8098_r3_ad1", true)]
    [InlineData("WindowsForms10.RICHEDIT50W.app.0.2bf8098_r3_ad1", true)]
    [InlineData("ThunderRT6TextBox", true)]
    [InlineData("TEdit", true)]
    [InlineData("TMaskEdit", true)]
    // 0x20 is another style in these classes: a list box, a button and so on would raise the shield.
    [InlineData("Button", false)]
    [InlineData("ListBox", false)]
    [InlineData("ComboBox", false)]
    [InlineData("Static", false)]
    [InlineData("WindowsForms10.BUTTON.app.0.2bf8098_r3_ad1", false)]
    [InlineData("WindowsForms10.Window.8.app.0.2bf8098_r3_ad1", false)]
    [InlineData("Chrome_RenderWidgetHostHWND", false)]
    [InlineData("TEditorHost", false)]
    public void The_password_style_is_read_on_edit_controls_only(string windowClass, bool isEdit)
    {
        Assert.Equal(isEdit, Win32FocusSource.IsEditClass(windowClass));
    }
}
