using System.Windows.Media.Imaging;
using XiaoheiDesktopPet.Contracts;

namespace XiaoheiDesktopPet.Characters;

/// <summary>
/// Slices a horizontal walk-cycle sprite sheet into frozen <see cref="CroppedBitmap"/> frames
/// validated against <see cref="WalkSheetConfig"/> and the decoded bitmap's actual dimensions.
/// </summary>
public static class WalkSheetSlicer
{
    public static IReadOnlyList<BitmapSource> SliceFrames(BitmapSource? sheet, WalkSheetConfig? config)
    {
        if ((sheet == null) || (config == null) || (config.FrameCount <= 0))
        {
            return Array.Empty<BitmapSource>();
        }

        int frameCount = config.FrameCount;
        int sheetWidth = sheet.PixelWidth;
        int sheetHeight = sheet.PixelHeight;

        if ((sheetWidth < frameCount) || (sheetHeight <= 0))
        {
            return Array.Empty<BitmapSource>();
        }

        int cellWidth;
        int cellHeight;

        bool metadataFitsSheet = (config.FrameWidth > 0)
            && (config.FrameHeight > 0)
            && (((long)config.FrameWidth * frameCount) <= sheetWidth)
            && (config.FrameHeight <= sheetHeight);

        if (metadataFitsSheet)
        {
            cellWidth = config.FrameWidth;
            cellHeight = config.FrameHeight;
        }
        else
        {
            // When DecodePixelHeight downscaled the sheet (or metadata omitted cell sizes), derive uniform cells.
            cellWidth = sheetWidth / frameCount;
            cellHeight = sheetHeight;
        }

        if ((cellWidth <= 0) || (cellHeight <= 0))
        {
            return Array.Empty<BitmapSource>();
        }

        var frames = new BitmapSource[frameCount];
        for (int i = 0; i < frameCount; i++)
        {
            var cropRect = new Int32Rect(i * cellWidth, 0, cellWidth, cellHeight);
            var cropped = new CroppedBitmap(sheet, cropRect);
            cropped.Freeze();
            frames[i] = cropped;
        }

        return frames;
    }
}
