using System;
using SkiaSharp;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Deforms a single side-view character bitmap across walk gait phases using a 2D skeletal
/// mesh warped via SkiaSharp <see cref="SKCanvas.DrawVertices"/>.
/// </summary>
public sealed class WalkMeshDeformer
{
    private const int GridColumns = 14;
    private const int GridRows = 14;
    private const float CanvasPaddingRatio = 0.18f;

    private const double LegInfluenceSigma = 0.14;
    private const double TailInfluenceSigma = 0.16;
    private const double HeadInfluenceSigma = 0.22;

    private const double LegStrideAmplitudeX = 0.085;
    private const double LegLiftAmplitudeY = 0.065;
    private const double HeadBobAmplitudeX = 0.012;
    private const double HeadBobAmplitudeY = 0.024;
    private const double TailSwayAmplitudeX = 0.032;
    private const double TailSwayAmplitudeY = 0.048;

    /// <summary>
    /// Renders one deformed gait frame for the given normalized cycle phase in [0, 1).
    /// Returns a newly allocated unpremultiplied BGRA8888 bitmap owned by the caller.
    /// </summary>
    public SKBitmap RenderDeformedFrame(
        SKBitmap sourceBitmap,
        WalkBoneRig boneRig,
        double phase,
        out SKPoint canvasOriginOffset)
    {
        ArgumentNullException.ThrowIfNull(sourceBitmap);
        ArgumentNullException.ThrowIfNull(boneRig);

        int sourceWidth = sourceBitmap.Width;
        int sourceHeight = sourceBitmap.Height;
        int padX = Math.Max(4, (int)Math.Ceiling(sourceWidth * CanvasPaddingRatio));
        int padY = Math.Max(4, (int)Math.Ceiling(sourceHeight * CanvasPaddingRatio));
        canvasOriginOffset = new SKPoint(padX, padY);

        int canvasWidth = sourceWidth + (padX * 2);
        int canvasHeight = sourceHeight + (padY * 2);

        BoneDisplacement[] bones = BuildBoneDisplacements(boneRig, phase);

        int vertexCount = (GridColumns + 1) * (GridRows + 1);
        var texCoords = new SKPoint[vertexCount];
        var positions = new SKPoint[vertexCount];

        int vertexIndex = 0;
        for (int row = 0; row <= GridRows; row++)
        {
            double v = (double)row / GridRows;
            float srcY = (float)(v * sourceHeight);

            for (int col = 0; col <= GridColumns; col++)
            {
                double u = (double)col / GridColumns;
                float srcX = (float)(u * sourceWidth);

                (double dx, double dy) = EvaluateDisplacement(u, v, bones);
                texCoords[vertexIndex] = new SKPoint(srcX, srcY);
                positions[vertexIndex] = new SKPoint(
                    padX + srcX + (float)(dx * sourceWidth),
                    padY + srcY + (float)(dy * sourceHeight));
                vertexIndex++;
            }
        }

        ushort[] indices = BuildGridTriangleIndices();

        var surfaceInfo = new SKImageInfo(canvasWidth, canvasHeight, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var surface = SKSurface.Create(surfaceInfo);
        surface.Canvas.Clear(SKColors.Transparent);

        using SKShader shader = SKShader.CreateBitmap(sourceBitmap, SKShaderTileMode.Clamp, SKShaderTileMode.Clamp);
        using var paint = new SKPaint
        {
            Shader = shader,
            FilterQuality = SKFilterQuality.High,
            IsAntialias = true
        };

        using SKVertices vertices = SKVertices.CreateCopy(
            SKVertexMode.Triangles,
            positions,
            texCoords,
            colors: null,
            indices);

        surface.Canvas.DrawVertices(vertices, SKBlendMode.SrcOver, paint);
        surface.Canvas.Flush();

        using SKImage snapshot = surface.Snapshot();
        var resultInfo = new SKImageInfo(canvasWidth, canvasHeight, SKColorType.Bgra8888, SKAlphaType.Unpremul);
        var result = new SKBitmap(resultInfo);
        using SKPixmap pixmap = result.PeekPixels();
        snapshot.ReadPixels(pixmap, 0, 0);
        return result;
    }

    /// <summary>
    /// Transforms a normalized (0..1) source point into deformed canvas pixel coordinates
    /// using the exact same skeletal weighting as <see cref="RenderDeformedFrame"/>.
    /// </summary>
    public SKPoint TransformSourcePointToDeformedCanvas(
        WalkNormalizedPoint sourcePoint,
        int sourceWidth,
        int sourceHeight,
        WalkBoneRig boneRig,
        double phase,
        SKPoint canvasOriginOffset)
    {
        ArgumentNullException.ThrowIfNull(boneRig);

        BoneDisplacement[] bones = BuildBoneDisplacements(boneRig, phase);
        (double dx, double dy) = EvaluateDisplacement(sourcePoint.X, sourcePoint.Y, bones);

        float x = canvasOriginOffset.X + (float)((sourcePoint.X + dx) * sourceWidth);
        float y = canvasOriginOffset.Y + (float)((sourcePoint.Y + dy) * sourceHeight);
        return new SKPoint(x, y);
    }

    private static BoneDisplacement[] BuildBoneDisplacements(WalkBoneRig rig, double phase)
    {
        double angle = phase * (Math.PI * 2.0);
        double sinA = Math.Sin(angle);
        double cosA = Math.Cos(angle);

        // Diagonal quadruped trot/walk gait: pair A (FL + BR) opposes pair B (FR + BL).
        double pairADx = sinA * LegStrideAmplitudeX;
        double pairADy = -Math.Max(0.0, cosA) * LegLiftAmplitudeY;

        double pairBDx = -sinA * LegStrideAmplitudeX;
        double pairBDy = -Math.Max(0.0, -cosA) * LegLiftAmplitudeY;

        double headDx = cosA * HeadBobAmplitudeX;
        double headDy = -Math.Sin(2.0 * angle) * HeadBobAmplitudeY;

        double tailDx = sinA * TailSwayAmplitudeX;
        double tailDy = -cosA * TailSwayAmplitudeY;

        return new[]
        {
            new BoneDisplacement(rig.FrontLeftLeg, pairADx, pairADy, LegInfluenceSigma),
            new BoneDisplacement(rig.BackRightLeg, pairADx, pairADy, LegInfluenceSigma),
            new BoneDisplacement(rig.FrontRightLeg, pairBDx, pairBDy, LegInfluenceSigma),
            new BoneDisplacement(rig.BackLeftLeg, pairBDx, pairBDy, LegInfluenceSigma),
            new BoneDisplacement(rig.Tail, tailDx, tailDy, TailInfluenceSigma),
            new BoneDisplacement(rig.Head, headDx, headDy, HeadInfluenceSigma)
        };
    }

    private static (double Dx, double Dy) EvaluateDisplacement(double u, double v, BoneDisplacement[] bones)
    {
        double weightedDx = 0.0;
        double weightedDy = 0.0;
        double totalWeight = 0.0;

        for (int i = 0; i < bones.Length; i++)
        {
            BoneDisplacement bone = bones[i];
            double du = u - bone.Pin.X;
            double dv = v - bone.Pin.Y;
            double distSq = (du * du) + (dv * dv);
            double twoSigmaSq = 2.0 * bone.Sigma * bone.Sigma;
            double weight = Math.Exp(-distSq / twoSigmaSq);

            weightedDx += weight * bone.Dx;
            weightedDy += weight * bone.Dy;
            totalWeight += weight;
        }

        double normalizer = Math.Max(1.0, totalWeight);
        return (weightedDx / normalizer, weightedDy / normalizer);
    }

    private static ushort[] BuildGridTriangleIndices()
    {
        int quadCount = GridColumns * GridRows;
        var indices = new ushort[quadCount * 6];
        int stride = GridColumns + 1;
        int cursor = 0;

        for (int row = 0; row < GridRows; row++)
        {
            for (int col = 0; col < GridColumns; col++)
            {
                ushort topLeft = (ushort)((row * stride) + col);
                ushort topRight = (ushort)(topLeft + 1);
                ushort bottomLeft = (ushort)(((row + 1) * stride) + col);
                ushort bottomRight = (ushort)(bottomLeft + 1);

                indices[cursor++] = topLeft;
                indices[cursor++] = topRight;
                indices[cursor++] = bottomLeft;

                indices[cursor++] = topRight;
                indices[cursor++] = bottomRight;
                indices[cursor++] = bottomLeft;
            }
        }

        return indices;
    }

    private readonly record struct BoneDisplacement(
        WalkNormalizedPoint Pin,
        double Dx,
        double Dy,
        double Sigma);
}
