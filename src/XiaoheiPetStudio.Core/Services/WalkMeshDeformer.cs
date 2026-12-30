using System;
using SkiaSharp;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Deforms a single side-view character bitmap across walk gait phases using a 2D skeletal
/// mesh warped via SkiaSharp <see cref="SKCanvas.DrawVertices"/> with constant-velocity stance
/// and C2-continuous swing arcs.
/// </summary>
public sealed class WalkMeshDeformer
{
    private const float CanvasPaddingRatio = 0.18f;
    private const double TorsoAnchorSigma = 0.14;

    /// <summary>
    /// Renders one deformed gait frame using the default <see cref="GaitProfile"/>.
    /// </summary>
    public SKBitmap RenderDeformedFrame(
        SKBitmap sourceBitmap,
        WalkBoneRig boneRig,
        double phase,
        out SKPoint canvasOriginOffset)
    {
        return RenderDeformedFrame(
            sourceBitmap,
            boneRig,
            GaitProfile.CreateDefault(),
            phase,
            out canvasOriginOffset);
    }

    /// <summary>
    /// Renders one deformed gait frame for the given normalized cycle phase in [0, 1)
    /// and <see cref="GaitProfile"/>. Returns an unpremultiplied BGRA8888 bitmap owned by the caller.
    /// </summary>
    public SKBitmap RenderDeformedFrame(
        SKBitmap sourceBitmap,
        WalkBoneRig boneRig,
        GaitProfile gaitProfile,
        double phase,
        out SKPoint canvasOriginOffset)
    {
        ArgumentNullException.ThrowIfNull(sourceBitmap);
        ArgumentNullException.ThrowIfNull(boneRig);
        ArgumentNullException.ThrowIfNull(gaitProfile);

        GaitProfile profile = gaitProfile.Normalized();
        int gridColumns = profile.GridColumns;
        int gridRows = profile.GridRows;

        int sourceWidth = sourceBitmap.Width;
        int sourceHeight = sourceBitmap.Height;
        int padX = Math.Max(4, (int)Math.Ceiling(sourceWidth * CanvasPaddingRatio));
        int padY = Math.Max(4, (int)Math.Ceiling(sourceHeight * CanvasPaddingRatio));
        canvasOriginOffset = new SKPoint(padX, padY);

        int canvasWidth = sourceWidth + (padX * 2);
        int canvasHeight = sourceHeight + (padY * 2);

        BoneDisplacement[] bones = BuildBoneDisplacements(boneRig, profile, phase);

        int vertexCount = (gridColumns + 1) * (gridRows + 1);
        var texCoords = new SKPoint[vertexCount];
        var positions = new SKPoint[vertexCount];

        int vertexIndex = 0;
        for (int row = 0; row <= gridRows; row++)
        {
            double v = (double)row / gridRows;
            float srcY = (float)(v * sourceHeight);

            for (int col = 0; col <= gridColumns; col++)
            {
                double u = (double)col / gridColumns;
                float srcX = (float)(u * sourceWidth);

                (double dx, double dy) = EvaluateDisplacement(u, v, bones);
                texCoords[vertexIndex] = new SKPoint(srcX, srcY);
                positions[vertexIndex] = new SKPoint(
                    padX + srcX + (float)(dx * sourceWidth),
                    padY + srcY + (float)(dy * sourceHeight));
                vertexIndex++;
            }
        }

        ushort[] indices = BuildGridTriangleIndices(gridColumns, gridRows);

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
    /// using the default <see cref="GaitProfile"/>.
    /// </summary>
    public SKPoint TransformSourcePointToDeformedCanvas(
        WalkNormalizedPoint sourcePoint,
        int sourceWidth,
        int sourceHeight,
        WalkBoneRig boneRig,
        double phase,
        SKPoint canvasOriginOffset)
    {
        return TransformSourcePointToDeformedCanvas(
            sourcePoint,
            sourceWidth,
            sourceHeight,
            boneRig,
            GaitProfile.CreateDefault(),
            phase,
            canvasOriginOffset);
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
        GaitProfile gaitProfile,
        double phase,
        SKPoint canvasOriginOffset)
    {
        ArgumentNullException.ThrowIfNull(boneRig);
        ArgumentNullException.ThrowIfNull(gaitProfile);

        GaitProfile profile = gaitProfile.Normalized();
        (double nx, double ny) = TransformNormalizedPoint(sourcePoint, boneRig, profile, phase);

        float x = canvasOriginOffset.X + (float)(nx * sourceWidth);
        float y = canvasOriginOffset.Y + (float)(ny * sourceHeight);
        return new SKPoint(x, y);
    }

    /// <summary>
    /// Evaluates the deformed normalized (0..1) position of a source point without rendering bitmaps.
    /// </summary>
    public (double X, double Y) TransformNormalizedPoint(
        WalkNormalizedPoint sourcePoint,
        WalkBoneRig boneRig,
        GaitProfile gaitProfile,
        double phase)
    {
        ArgumentNullException.ThrowIfNull(boneRig);
        ArgumentNullException.ThrowIfNull(gaitProfile);

        GaitProfile profile = gaitProfile.Normalized();
        BoneDisplacement[] bones = BuildBoneDisplacements(boneRig, profile, phase);
        (double dx, double dy) = EvaluateDisplacement(sourcePoint.X, sourcePoint.Y, bones);
        return (sourcePoint.X + dx, sourcePoint.Y + dy);
    }

    /// <summary>
    /// Evaluates deformed normalized (0..1) positions for multiple source points at the same
    /// gait phase while building skeletal displacements only once.
    /// </summary>
    public void TransformNormalizedPoints(
        ReadOnlySpan<WalkNormalizedPoint> sourcePoints,
        WalkBoneRig boneRig,
        GaitProfile normalizedProfile,
        double phase,
        Span<(double X, double Y)> destination)
    {
        ArgumentNullException.ThrowIfNull(boneRig);
        ArgumentNullException.ThrowIfNull(normalizedProfile);

        if (destination.Length < sourcePoints.Length)
        {
            throw new ArgumentException("Destination span is shorter than sourcePoints.", nameof(destination));
        }

        BoneDisplacement[] bones = BuildBoneDisplacements(boneRig, normalizedProfile, phase);
        for (int i = 0; i < sourcePoints.Length; i++)
        {
            WalkNormalizedPoint pt = sourcePoints[i];
            (double dx, double dy) = EvaluateDisplacement(pt.X, pt.Y, bones);
            destination[i] = (pt.X + dx, pt.Y + dy);
        }
    }

    /// <summary>
    /// Measures the actual mean horizontal stance travel (in normalized source-width units)
    /// of the 4 deformed paws relative to the deformed Anchor Point, accounting for Gaussian
    /// inter-bone attenuation and torso anchor motion.
    /// </summary>
    public double ComputeMeanRelativeStanceTravelNormX(
        WalkBoneRig boneRig,
        GaitProfile gaitProfile)
    {
        ArgumentNullException.ThrowIfNull(boneRig);
        ArgumentNullException.ThrowIfNull(gaitProfile);

        GaitProfile profile = gaitProfile.Normalized();
        (WalkNormalizedPoint Pin, double Offset)[] limbs =
        {
            (boneRig.FrontLeftLeg, profile.FrontLeftPhaseOffset),
            (boneRig.BackRightLeg, profile.BackRightPhaseOffset),
            (boneRig.FrontRightLeg, profile.FrontRightPhaseOffset),
            (boneRig.BackLeftLeg, profile.BackLeftPhaseOffset)
        };

        Span<WalkNormalizedPoint> pair = stackalloc WalkNormalizedPoint[2];
        Span<(double X, double Y)> startPts = stackalloc (double X, double Y)[2];
        Span<(double X, double Y)> endPts = stackalloc (double X, double Y)[2];

        double travelSum = 0.0;
        for (int i = 0; i < limbs.Length; i++)
        {
            pair[0] = limbs[i].Pin;
            pair[1] = profile.AnchorPoint;

            double touchdownPhase = GaitProfile.WrapPhase(limbs[i].Offset);
            double liftoffPhase = GaitProfile.WrapPhase(limbs[i].Offset + profile.DutyFactor);

            TransformNormalizedPoints(pair, boneRig, profile, touchdownPhase, startPts);
            TransformNormalizedPoints(pair, boneRig, profile, liftoffPhase, endPts);

            double relStartX = startPts[0].X - startPts[1].X;
            double relEndX = endPts[0].X - endPts[1].X;
            double stanceTravel = Math.Max(0.0, relStartX - relEndX);
            travelSum += stanceTravel;
        }

        return travelSum / limbs.Length;
    }

    /// <summary>
    /// Evaluates the C2-continuous stance/swing limb curve for a wrapped phase in [0, 1).
    /// During stance [0, DutyFactor], horizontal velocity is constant (-2*Ax/D) and vertical lift is 0.
    /// During swing [DutyFactor, 1), a quintic Hermite horizontal curve and C2 sextic lift arc
    /// join liftoff and touchdown with zero acceleration discontinuity.
    /// </summary>
    public static (double Dx, double Dy, bool IsStance) EvaluateLimbDisplacement(
        double localPhase,
        double dutyFactor,
        double strideAmplitudeX,
        double liftAmplitudeY)
    {
        double u = GaitProfile.WrapPhase(localPhase);
        double d = Math.Clamp(dutyFactor, GaitProfile.MinDutyFactor, GaitProfile.MaxDutyFactor);

        if (u <= d)
        {
            double s = u / d;
            double dx = strideAmplitudeX * (1.0 - (2.0 * s));
            return (dx, 0.0, true);
        }

        double swingDuration = 1.0 - d;
        double tau = (u - d) / swingDuration;
        double tau2 = tau * tau;
        double tau3 = tau2 * tau;
        double tau4 = tau3 * tau;
        double tau5 = tau4 * tau;

        // Quintic Hermite basis functions for x(0)=-Ax, x(1)=+Ax, x'(0)=x'(1)=m, x''(0)=x''(1)=0.
        double h0 = 1.0 - (10.0 * tau3) + (15.0 * tau4) - (6.0 * tau5);
        double h1 = tau - (6.0 * tau3) + (8.0 * tau4) - (3.0 * tau5);
        double h3 = (10.0 * tau3) - (15.0 * tau4) + (6.0 * tau5);
        double h4 = (-4.0 * tau3) + (7.0 * tau4) - (3.0 * tau5);

        double stanceSlopeWrtTau = (-2.0 * strideAmplitudeX * swingDuration) / d;
        double swingDx = (-strideAmplitudeX * h0)
            + (stanceSlopeWrtTau * h1)
            + (strideAmplitudeX * h3)
            + (stanceSlopeWrtTau * h4);

        // Symmetric C2 lift bell 64 * tau^3 * (1 - tau)^3 peaking at 1.0 at tau = 0.5.
        double oneMinusTau = 1.0 - tau;
        double liftFactor = 64.0 * tau3 * oneMinusTau * oneMinusTau * oneMinusTau;
        double swingDy = -liftAmplitudeY * liftFactor;

        return (swingDx, swingDy, false);
    }

    private static BoneDisplacement[] BuildBoneDisplacements(
        WalkBoneRig rig,
        GaitProfile profile,
        double phase)
    {
        double wrappedPhase = GaitProfile.WrapPhase(phase);
        double angle = wrappedPhase * (Math.PI * 2.0);

        (double flDx, double flDy, _) = EvaluateLimbDisplacement(
            wrappedPhase - profile.FrontLeftPhaseOffset,
            profile.DutyFactor,
            profile.LegStrideAmplitudeX,
            profile.LegLiftAmplitudeY);

        (double brDx, double brDy, _) = EvaluateLimbDisplacement(
            wrappedPhase - profile.BackRightPhaseOffset,
            profile.DutyFactor,
            profile.LegStrideAmplitudeX,
            profile.LegLiftAmplitudeY);

        (double frDx, double frDy, _) = EvaluateLimbDisplacement(
            wrappedPhase - profile.FrontRightPhaseOffset,
            profile.DutyFactor,
            profile.LegStrideAmplitudeX,
            profile.LegLiftAmplitudeY);

        (double blDx, double blDy, _) = EvaluateLimbDisplacement(
            wrappedPhase - profile.BackLeftPhaseOffset,
            profile.DutyFactor,
            profile.LegStrideAmplitudeX,
            profile.LegLiftAmplitudeY);

        double headDx = Math.Cos(angle) * profile.HeadBobAmplitudeX;
        double headDy = -Math.Sin(2.0 * angle) * profile.HeadBobAmplitudeY;

        double tailDx = Math.Sin(angle) * profile.TailSwayAmplitudeX;
        double tailDy = -Math.Cos(angle) * profile.TailSwayAmplitudeY;

        return new[]
        {
            new BoneDisplacement(rig.FrontLeftLeg, flDx, flDy, profile.LegInfluenceSigma),
            new BoneDisplacement(rig.BackRightLeg, brDx, brDy, profile.LegInfluenceSigma),
            new BoneDisplacement(rig.FrontRightLeg, frDx, frDy, profile.LegInfluenceSigma),
            new BoneDisplacement(rig.BackLeftLeg, blDx, blDy, profile.LegInfluenceSigma),
            new BoneDisplacement(rig.Tail, tailDx, tailDy, profile.TailInfluenceSigma),
            new BoneDisplacement(rig.Head, headDx, headDy, profile.HeadInfluenceSigma),
            // Anchor the torso around AnchorPoint so head/tail motion does not pull the torso or planted paws.
            new BoneDisplacement(profile.AnchorPoint, 0.0, 0.0, TorsoAnchorSigma)
        };
    }

    private const double CompactSupportMultiplier = 2.0;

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
            double supportRadius = bone.Sigma * CompactSupportMultiplier;
            double distSq = (du * du) + (dv * dv);
            if (distSq >= (supportRadius * supportRadius))
            {
                continue;
            }

            // Compact-support Wendland C2 RBF: (1 - r)^4 * (4r + 1).
            // Preserves C2 mesh smoothness while preventing adjacent leg/tail cross-talk.
            double r = Math.Sqrt(distSq) / supportRadius;
            double oneMinusR = 1.0 - r;
            double oneMinusR2 = oneMinusR * oneMinusR;
            double weight = oneMinusR2 * oneMinusR2 * ((4.0 * r) + 1.0);

            weightedDx += weight * bone.Dx;
            weightedDy += weight * bone.Dy;
            totalWeight += weight;
        }

        double normalizer = Math.Max(1.0, totalWeight);
        return (weightedDx / normalizer, weightedDy / normalizer);
    }

    private static ushort[] BuildGridTriangleIndices(int gridColumns, int gridRows)
    {
        int quadCount = gridColumns * gridRows;
        var indices = new ushort[quadCount * 6];
        int stride = gridColumns + 1;
        int cursor = 0;

        for (int row = 0; row < gridRows; row++)
        {
            for (int col = 0; col < gridColumns; col++)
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
