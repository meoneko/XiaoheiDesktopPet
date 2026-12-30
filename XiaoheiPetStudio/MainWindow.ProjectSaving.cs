using System;
using System.ComponentModel;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using XiaoheiPetStudio.Models;
using XiaoheiPetStudio.Services;

namespace XiaoheiPetStudio;

public partial class MainWindow
{
    private const string UnsavedWorkTitle = "XiaoheiPetStudio";
    private const string UnsavedWorkQuestion = "Dự án chưa được lưu. Bạn có muốn lưu trước khi đóng không?";
    private const string OverwriteQuestion =
        "Thư mục này có một bản dự án được lưu từ nơi khác, ví dụ do agent, sau lần cuối Studio đọc nó. "
        + "Lưu bây giờ sẽ ghi đè bản đó. Bạn vẫn muốn lưu?";

    private StudioWorkSnapshot? _savedWork;

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        e.Cancel = e.Cancel || !CanLeaveWork();
    }

    private bool CanLeaveWork()
    {
        if ((_savedWork == null) || _savedWork.IsSameWorkAs(TakeWorkSnapshot()))
        {
            return true;
        }

        // The pet can ask a minimized Studio to close, and the question must not stay out of sight.
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
        MessageBoxResult answer = MessageBox.Show(
            this, UnsavedWorkQuestion, UnsavedWorkTitle, MessageBoxButton.YesNoCancel, MessageBoxImage.Warning);
        return answer switch
        {
            MessageBoxResult.Yes => TrySaveProject(),
            MessageBoxResult.No => true,
            _ => false
        };
    }

    private void OnSaveProjectClick(object sender, RoutedEventArgs e) => TrySaveProject();

    private bool ConfirmOverwrite() => MessageBox.Show(
        this,
        OverwriteQuestion,
        UnsavedWorkTitle,
        MessageBoxButton.YesNo,
        MessageBoxImage.Warning,
        MessageBoxResult.No) == MessageBoxResult.Yes;

    private bool TrySaveProject()
    {
        string? targetDir = _currentProjectDirectory;
        if (string.IsNullOrWhiteSpace(targetDir))
        {
            string defaultRoot = StudioProjectService.ResolveDefaultProjectsRoot();
            string charId = string.IsNullOrWhiteSpace(CharacterIdTextBox.Text)
                ? StudioProjectManifest.DefaultCharacterId
                : CharacterIdTextBox.Text.Trim();
            string suggestedDir = Path.Combine(defaultRoot, charId);

            OpenFolderDialog dialog = CreateOpenFolderDialog(
                "Chọn thư mục lưu Studio Project (ngoài thư mục Characters)",
                suggestedDir,
                defaultRoot);

            if (dialog.ShowDialog(this) != true)
            {
                return false;
            }

            targetDir = dialog.FolderName;
        }

        if (StudioProjectService.IsNewerOnDisk(targetDir, _workspace) && !ConfirmOverwrite())
        {
            return false;
        }

        try
        {
            _workspace.RefreshPreview(ReadCleanupOptionsFromInputs());
            WalkBakerTab.SyncToWorkspace();
            StudioProjectManifest manifest = _projectService.SaveProject(
                targetDir,
                _workspace,
                CharacterIdTextBox.Text,
                DisplayNameTextBox.Text,
                badgeColorHex: _currentBadgeColorHex,
                charactersRootDirectory: OutputFolderTextBox.Text);
            _currentProjectDirectory = Path.GetFullPath(targetDir);

            StatusTextBlock.Text = $"Đã lưu Studio Project '{manifest.DisplayName}' tại: {_currentProjectDirectory}";
            MarkAsSaved();
            return true;
        }
        catch (Exception ex)
        {
            StatusTextBlock.Text = $"Không thể lưu dự án: {ex.Message}";
            return false;
        }
    }

    private void MarkAsSaved() => _savedWork = TakeWorkSnapshot();

    private StudioWorkSnapshot TakeWorkSnapshot() => new(
        _workspace,
        ReadCleanupOptionsFromInputs(),
        WalkBakerTab.ReadSettings(_workspace.WalkSettings),
        CharacterIdTextBox.Text,
        DisplayNameTextBox.Text);
}
