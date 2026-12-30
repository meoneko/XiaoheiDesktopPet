using System;
using System.Collections.Generic;
using SkiaSharp;
using XiaoheiPetStudio.Models;

namespace XiaoheiPetStudio.Services;

/// <summary>
/// Pure-C#/SkiaSharp semantic landmark-guided bidirectional Thin-Plate Spline (TPS) RBF
/// mesh warp interpolator. Designed for sparse 4-6 frame AI grid sheets with large pose jumps
/// and crossing limbs.
/// </summary>
public sealed class LandmarkMeshWarpInterpolator : IFrameInterpolator
{
    private const double TpsRegularization = 1e-2;
    private const int MeshCellStepPx = 4;
    private const double DefaultHeadFallbackX = 0.72;
    private const double DefaultHeadFallbackY = 0.28;
    private const double DefaultTailFallbackX = 0.16;
    private const double DefaultTailFallbackY = 0.45;
    private const double DefaultFrontLegFallbackX = 0.65;
    private const double DefaultBackLegFallbackX = 0.35;
    private const double DefaultLegFallbackY = 0.92;
    private const double DefaultAnchorFallbackX = 0.50;
    private const double DefaultAnchorFallbackY = 0.52;
    private const double LowerLimbRegionStartRatio = 0.68;
    private const double UpperHeadRegionEndRatio = 0.42;

    public string Name => "LandmarkMeshWarp";

    public FrameInterpolationResult Interpolate(FrameInterpolationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        int keyCount = request.Keyframes.Count;
        var dilatedCache = new SKColor[keyCount][];
        var landmarkCache = new SKPoint[keyCount][];

        for (int i = 0; i < keyCount; i++)
        {
            SKBitmap kf = request.Keyframes[i];
            dilatedCache[i] = RgbaSynthesisPipeline.DilateEdgeColors(
                kf,
                request.AlphaCutoff,
                request.EdgeDilationRadiusPx);

            GridFrameLandmarks lm = ((request.Landmarks is not null) && (i < request.Landmarks.Count))
                ? request.Landmarks[i].Clamp()
                : EstimateLandmarksFromSilhouette(kf, request.AlphaCutoff);

            landmarkCache[i] = BuildControlPoints(lm, kf.Width, kf.Height);
        }

        return SynthesisQualityEvaluator.ExecuteWithFallback(
            Name,
            request,
            (fromIdx, toIdx, t) => SynthesizePairFrame(
                request.Keyframes[fromIdx],
                request.Keyframes[toIdx],
                dilatedCache[fromIdx],
                dilatedCache[toIdx],
                landmarkCache[fromIdx],
                landmarkCache[toIdx],
                t,
                request.AlphaCutoff,
                request.OcclusionThresholdPx));
    }

    private static WarpedPairBuffers SynthesizePairFrame(
        SKBitmap keyA,
        SKBitmap keyB,
        SKColor[] dilatedA,
        SKColor[] dilatedB,
        SKPoint[] ptsA,
        SKPoint[] ptsB,
        double t,
        byte alphaCutoff,
        double occlusionThresholdPx)
    {
        int width = keyA.Width;
        int height = keyA.Height;
        int total = width * height;

        var ptsT = new SKPoint[ptsA.Length];
        for (int k = 0; k < ptsA.Length; k++)
        {
            ptsT[k] = new SKPoint(
                (float)((ptsA[k].X * (1.0 - t)) + (ptsB[k].X * t)),
                (float)((ptsA[k].Y * (1.0 - t)) + (ptsB[k].Y * t)));
        }

        TpsTransform warpTtoA = SolveTps(ptsT, ptsA);
        TpsTransform warpTtoB = SolveTps(ptsT, ptsB);
        TpsTransform warpAtoB = SolveTps(ptsA, ptsB);
        TpsTransform warpBtoA = SolveTps(ptsB, ptsA);

        var warpedA = new SKColor[total];
        var warpedB = new SKColor[total];
        var occA = new bool[total];
        var occB = new bool[total];

        double occThreshSq = occlusionThresholdPx * occlusionThresholdPx;

        // Evaluate TPS on a coarse grid and bilinearly interpolate per pixel for speed.
        int gridCols = ((width - 1) / MeshCellStepPx) + 2;
        int gridRows = ((height - 1) / MeshCellStepPx) + 2;

        var gridAx = new float[gridRows * gridCols];
        var gridAy = new float[gridRows * gridCols];
        var gridBx = new float[gridRows * gridCols];
        var gridBy = new float[gridRows * gridCols];
        var gridOccA = new float[gridRows * gridCols];
        var gridOccB = new float[gridRows * gridCols];

        for (int gy = 0; gy < gridRows; gy++)
        {
            float py = Math.Min(height - 1, gy * MeshCellStepPx);
            int gRow = gy * gridCols;

            for (int gx = 0; gx < gridCols; gx++)
            {
                float px = Math.Min(width - 1, gx * MeshCellStepPx);
                int gIdx = gRow + gx;

                SKPoint pA = warpTtoA.Evaluate(px, py);
                SKPoint pB = warpTtoB.Evaluate(px, py);

                gridAx[gIdx] = pA.X;
                gridAy[gIdx] = pA.Y;
                gridBx[gIdx] = pB.X;
                gridBy[gIdx] = pB.Y;

                SKPoint pAB = warpAtoB.Evaluate(pA.X, pA.Y);
                SKPoint pBA = warpBtoA.Evaluate(pB.X, pB.Y);

                double errA = ((pAB.X - pB.X) * (pAB.X - pB.X)) + ((pAB.Y - pB.Y) * (pAB.Y - pB.Y));
                double errB = ((pBA.X - pA.X) * (pBA.X - pA.X)) + ((pBA.Y - pA.Y) * (pBA.Y - pA.Y));

                gridOccA[gIdx] = errA > occThreshSq ? 1f : 0f;
                gridOccB[gIdx] = errB > occThreshSq ? 1f : 0f;
            }
        }

        for (int y = 0; y < height; y++)
        {
            int gy0 = y / MeshCellStepPx;
            int gy1 = Math.Min(gridRows - 1, gy0 + 1);
            double fy = (y - (gy0 * MeshCellStepPx)) / (double)MeshCellStepPx;
            int rowOffset = y * width;

            for (int x = 0; x < width; x++)
            {
                int gx0 = x / MeshCellStepPx;
                int gx1 = Math.Min(gridCols - 1, gx0 + 1);
                double fx = (x - (gx0 * MeshCellStepPx)) / (double)MeshCellStepPx;

                int i00 = (gy0 * gridCols) + gx0;
                int i10 = (gy0 * gridCols) + gx1;
                int i01 = (gy1 * gridCols) + gx0;
                int i11 = (gy1 * gridCols) + gx1;

                double ax = Bilerp(gridAx[i00], gridAx[i10], gridAx[i01], gridAx[i11], fx, fy);
                double ay = Bilerp(gridAy[i00], gridAy[i10], gridAy[i01], gridAy[i11], fx, fy);
                double bx = Bilerp(gridBx[i00], gridBx[i10], gridBx[i01], gridBx[i11], fx, fy);
                double by = Bilerp(gridBy[i00], gridBy[i10], gridBy[i01], gridBy[i11], fx, fy);

                int idx = rowOffset + x;
                warpedA[idx] = RgbaSynthesisPipeline.SampleBilinear(dilatedA, width, height, ax, ay);
                warpedB[idx] = RgbaSynthesisPipeline.SampleBilinear(dilatedB, width, height, bx, by);

                double oA = Bilerp(gridOccA[i00], gridOccA[i10], gridOccA[i01], gridOccA[i11], fx, fy);
                double oB = Bilerp(gridOccB[i00], gridOccB[i10], gridOccB[i01], gridOccB[i11], fx, fy);
                occA[idx] = (oA > 0.5) || ((warpedA[idx].Alpha <= alphaCutoff) && (warpedB[idx].Alpha > alphaCutoff));
                occB[idx] = (oB > 0.5) || ((warpedB[idx].Alpha <= alphaCutoff) && (warpedA[idx].Alpha > alphaCutoff));
            }
        }

        SKBitmap blended = RgbaSynthesisPipeline.BlendWarpedFrames(
            warpedA,
            warpedB,
            occA,
            occB,
            width,
            height,
            t,
            alphaCutoff);

        return new WarpedPairBuffers(blended, warpedA, warpedB, occA, occB);
    }

    private static double Bilerp(double v00, double v10, double v01, double v11, double fx, double fy)
    {
        double top = v00 + ((v10 - v00) * fx);
        double bottom = v01 + ((v11 - v01) * fx);
        return top + ((bottom - top) * fy);
    }

    private static SKPoint[] BuildControlPoints(GridFrameLandmarks lm, int width, int height)
    {
        return new[]
        {
            new SKPoint((float)(lm.Head.X * width), (float)(lm.Head.Y * height)),
            new SKPoint((float)(lm.Tail.X * width), (float)(lm.Tail.Y * height)),
            new SKPoint((float)(lm.FrontLeftLeg.X * width), (float)(lm.FrontLeftLeg.Y * height)),
            new SKPoint((float)(lm.FrontRightLeg.X * width), (float)(lm.FrontRightLeg.Y * height)),
            new SKPoint((float)(lm.BackLeftLeg.X * width), (float)(lm.BackLeftLeg.Y * height)),
            new SKPoint((float)(lm.BackRightLeg.X * width), (float)(lm.BackRightLeg.Y * height)),
            new SKPoint((float)(lm.Anchor.X * width), (float)(lm.Anchor.Y * height)),
            new SKPoint(0f, 0f),
            new SKPoint(width - 1f, 0f),
            new SKPoint(0f, height - 1f),
            new SKPoint(width - 1f, height - 1f)
        };
    }

    private static GridFrameLandmarks EstimateLandmarksFromSilhouette(SKBitmap bitmap, byte alphaCutoff)
    {
        SKRect bounds = WalkFrameAligner.MeasureContentBounds(bitmap, alphaCutoff);
        int width = bitmap.Width;
        int height = bitmap.Height;
        SKColor[] pixels = bitmap.Pixels;
        double w = Math.Max(1.0, width);
        double h = Math.Max(1.0, height);

        double centerX = (bounds.Left + bounds.Right) * 0.5;
        double upperYLimit = bounds.Top + (bounds.Height * UpperHeadRegionEndRatio);
        double lowerYStart = bounds.Top + (bounds.Height * LowerLimbRegionStartRatio);

        double headSumX = 0.0;
        double headSumY = 0.0;
        int headCount = 0;

        double tailSumX = 0.0;
        double tailSumY = 0.0;
        int tailCount = 0;

        double frontLegSumX = 0.0;
        double frontLegSumY = 0.0;
        int frontLegCount = 0;

        double backLegSumX = 0.0;
        double backLegSumY = 0.0;
        int backLegCount = 0;

        double totalX = 0.0;
        double totalY = 0.0;
        int totalCount = 0;

        for (int y = (int)bounds.Top; y < Math.Min(height, (int)Math.Ceiling(bounds.Bottom)); y++)
        {
            int row = y * width;
            for (int x = (int)bounds.Left; x < Math.Min(width, (int)Math.Ceiling(bounds.Right)); x++)
            {
                if (pixels[row + x].Alpha <= alphaCutoff)
                {
                    continue;
                }

                totalX += x;
                totalY += y;
                totalCount++;

                if ((y <= upperYLimit) && (x >= centerX))
                {
                    headSumX += x;
                    headSumY += y;
                    headCount++;
                }

                if ((y <= lowerYStart) && (x < bounds.Left + (bounds.Width * 0.30)))
                {
                    tailSumX += x;
                    tailSumY += y;
                    tailCount++;
                }

                if (y >= lowerYStart)
                {
                    if (x >= centerX)
                    {
                        frontLegSumX += x;
                        frontLegSumY += y;
                        frontLegCount++;
                    }
                    else
                    {
                        backLegSumX += x;
                        backLegSumY += y;
                        backLegCount++;
                    }
                }
            }
        }

        double left = bounds.Left / w;
        double top = bounds.Top / h;
        double cw = bounds.Width / w;
        double ch = bounds.Height / h;

        WalkNormalizedPoint head = headCount > 0
            ? new WalkNormalizedPoint((headSumX / headCount) / w, (headSumY / headCount) / h)
            : new WalkNormalizedPoint(left + (cw * DefaultHeadFallbackX), top + (ch * DefaultHeadFallbackY));

        WalkNormalizedPoint tail = tailCount > 0
            ? new WalkNormalizedPoint((tailSumX / tailCount) / w, (tailSumY / tailCount) / h)
            : new WalkNormalizedPoint(left + (cw * DefaultTailFallbackX), top + (ch * DefaultTailFallbackY));

        WalkNormalizedPoint frontCenter = frontLegCount > 0
            ? new WalkNormalizedPoint((frontLegSumX / frontLegCount) / w, (frontLegSumY / frontLegCount) / h)
            : new WalkNormalizedPoint(left + (cw * DefaultFrontLegFallbackX), top + (ch * DefaultLegFallbackY));

        WalkNormalizedPoint backCenter = backLegCount > 0
            ? new WalkNormalizedPoint((backLegSumX / backLegCount) / w, (backLegSumY / backLegCount) / h)
            : new WalkNormalizedPoint(left + (cw * DefaultBackLegFallbackX), top + (ch * DefaultLegFallbackY));

        WalkNormalizedPoint anchor = totalCount > 0
            ? new WalkNormalizedPoint((totalX / totalCount) / w, (totalY / totalCount) / h)
            : new WalkNormalizedPoint(left + (cw * DefaultAnchorFallbackX), top + (ch * DefaultAnchorFallbackY));

        return new GridFrameLandmarks
        {
            Head = head,
            Tail = tail,
            FrontLeftLeg = new WalkNormalizedPoint(frontCenter.X - (cw * 0.04), frontCenter.Y),
            FrontRightLeg = new WalkNormalizedPoint(frontCenter.X + (cw * 0.04), frontCenter.Y),
            BackLeftLeg = new WalkNormalizedPoint(backCenter.X - (cw * 0.04), backCenter.Y),
            BackRightLeg = new WalkNormalizedPoint(backCenter.X + (cw * 0.04), backCenter.Y),
            Anchor = anchor
        }.Clamp();
    }

    private static TpsTransform SolveTps(SKPoint[] sourcePts, SKPoint[] targetPts)
    {
        int n = sourcePts.Length;
        int dim = n + 3;
        var matrix = new double[dim, dim];
        var rhsX = new double[dim];
        var rhsY = new double[dim];

        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                if (i == j)
                {
                    matrix[i, j] = TpsRegularization;
                }
                else
                {
                    double dx = sourcePts[i].X - sourcePts[j].X;
                    double dy = sourcePts[i].Y - sourcePts[j].Y;
                    double r2 = (dx * dx) + (dy * dy);
                    matrix[i, j] = TpsKernel(r2);
                }
            }

            matrix[i, n] = 1.0;
            matrix[i, n + 1] = sourcePts[i].X;
            matrix[i, n + 2] = sourcePts[i].Y;

            matrix[n, i] = 1.0;
            matrix[n + 1, i] = sourcePts[i].X;
            matrix[n + 2, i] = sourcePts[i].Y;

            rhsX[i] = targetPts[i].X;
            rhsY[i] = targetPts[i].Y;
        }

        double[] weightsX = SolveLinearSystem(matrix, rhsX, dim);
        double[] weightsY = SolveLinearSystem(matrix, rhsY, dim);
        return new TpsTransform(sourcePts, weightsX, weightsY);
    }

    private static double TpsKernel(double r2)
    {
        return r2 > 1e-9 ? r2 * Math.Log(r2) * 0.5 : 0.0;
    }

    private static double[] SolveLinearSystem(double[,] matrixInput, double[] rhsInput, int n)
    {
        var a = (double[,])matrixInput.Clone();
        var b = (double[])rhsInput.Clone();

        for (int col = 0; col < n; col++)
        {
            int pivot = col;
            double maxAbs = Math.Abs(a[col, col]);
            for (int row = col + 1; row < n; row++)
            {
                double val = Math.Abs(a[row, col]);
                if (val > maxAbs)
                {
                    maxAbs = val;
                    pivot = row;
                }
            }

            if (pivot != col)
            {
                for (int k = col; k < n; k++)
                {
                    (a[col, k], a[pivot, k]) = (a[pivot, k], a[col, k]);
                }

                (b[col], b[pivot]) = (b[pivot], b[col]);
            }

            double diag = Math.Abs(a[col, col]) < 1e-10 ? 1e-10 : a[col, col];
            for (int row = col + 1; row < n; row++)
            {
                double factor = a[row, col] / diag;
                for (int k = col; k < n; k++)
                {
                    a[row, k] -= factor * a[col, k];
                }

                b[row] -= factor * b[col];
            }
        }

        var x = new double[n];
        for (int row = n - 1; row >= 0; row--)
        {
            double sum = b[row];
            for (int k = row + 1; k < n; k++)
            {
                sum -= a[row, k] * x[k];
            }

            double diag = Math.Abs(a[row, row]) < 1e-10 ? 1e-10 : a[row, row];
            x[row] = sum / diag;
        }

        return x;
    }

    private sealed class TpsTransform
    {
        private readonly SKPoint[] _controlPoints;
        private readonly double[] _weightsX;
        private readonly double[] _weightsY;

        public TpsTransform(SKPoint[] controlPoints, double[] weightsX, double[] weightsY)
        {
            _controlPoints = controlPoints;
            _weightsX = weightsX;
            _weightsY = weightsY;
        }

        public SKPoint Evaluate(float x, float y)
        {
            int n = _controlPoints.Length;
            double outX = _weightsX[n] + (_weightsX[n + 1] * x) + (_weightsX[n + 2] * y);
            double outY = _weightsY[n] + (_weightsY[n + 1] * x) + (_weightsY[n + 2] * y);

            for (int i = 0; i < n; i++)
            {
                double dx = x - _controlPoints[i].X;
                double dy = y - _controlPoints[i].Y;
                double k = TpsKernel((dx * dx) + (dy * dy));
                outX += _weightsX[i] * k;
                outY += _weightsY[i] * k;
            }

            return new SKPoint((float)outX, (float)outY);
        }
    }
}
