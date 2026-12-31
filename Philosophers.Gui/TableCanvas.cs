using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Philosophers.Core;

namespace Philosophers.Gui;

public sealed class TableCanvas : Control
{
    public const double StarvationWarnMs = 100.0;
    public const double StarvationCriticalMs = 300.0;

    private static readonly IBrush BgBrush = Brush.Parse("#0F172A");
    private static readonly IBrush TableBrush = Brush.Parse("#1E293B");
    private static readonly IPen TablePen = new Pen(Brush.Parse("#334155"), 2);
    private static readonly IPen DeadlockTablePen = new Pen(Brush.Parse("#EF4444"), 3);
    private static readonly IPen LivelockTablePen = new Pen(Brush.Parse("#F59E0B"), 3);

    private static readonly IBrush ThinkingBrush = Brush.Parse("#3B82F6");
    private static readonly IBrush HungryBrush = Brush.Parse("#F59E0B");
    private static readonly IBrush CleaningBrush = Brush.Parse("#A855F7");
    private static readonly IBrush EatingBrush = Brush.Parse("#22C55E");
    private static readonly IBrush StarvingRingBrush = Brush.Parse("#EF4444");
    private static readonly IBrush StarvingHaloBrush = Brush.Parse("#44EF4444");
    private static readonly IPen NodeBorderPen = new Pen(Brush.Parse("#E2E8F0"), 1.5);
    private static readonly IPen StarvingTrackPen = new Pen(Brush.Parse("#33EF4444"), 3.5);
    private static readonly IPen StarvingArcPen = new Pen(Brush.Parse("#EF4444"), 3.5, lineCap: PenLineCap.Round);
    private static readonly IPen StarvingCriticalPen = new Pen(Brush.Parse("#EF4444"), 4);

    private static readonly IPen FreeForkPen = new Pen(Brush.Parse("#64748B"), 2.5);
    private static readonly IPen HeldForkPen = new Pen(Brush.Parse("#FDE047"), 3);
    private static readonly IPen CleaningForkPen = new Pen(Brush.Parse("#C084FC"), 3.5);
    private static readonly IPen EatingForkPen = new Pen(Brush.Parse("#4ADE80"), 3);
    private static readonly IPen WaitingForkPen = new Pen(
        Brush.Parse("#94A3B8"),
        2,
        dashStyle: new DashStyle([5.0, 4.0], 0));

    private static readonly IBrush TextBrush = Brush.Parse("#F8FAFC");
    private static readonly IBrush MutedTextBrush = Brush.Parse("#94A3B8");
    private static readonly IBrush DangerTextBrush = Brush.Parse("#F87171");
    private static readonly IBrush WarningTextBrush = Brush.Parse("#FBBF24");
    private static readonly IBrush SkullBadgeBrush = Brush.Parse("#991B1B");
    private static readonly IPen SkullBadgePen = new Pen(Brush.Parse("#FCA5A5"), 1.2);
    private static readonly IBrush SkullBoneBrush = Brush.Parse("#F8FAFC");
    private static readonly IBrush SkullEyeBrush = Brush.Parse("#1E293B");

    private SimulationSnapshot? _snapshot;

    public void UpdateSnapshot(SimulationSnapshot? snapshot)
    {
        _snapshot = snapshot;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        var bounds = new Rect(Bounds.Size);
        context.FillRectangle(BgBrush, bounds);

        DrawLegend(context);

        double cx = bounds.Width / 2;
        double cy = bounds.Height / 2;
        double minDim = Math.Min(bounds.Width, bounds.Height);
        double philRadius = minDim * 0.38;
        double tableRadius = philRadius * 0.72;

        if (_snapshot is null)
        {
            context.DrawEllipse(TableBrush, TablePen, new Point(cx, cy), tableRadius, tableRadius);
            DrawCenteredText(context, "Select a strategy and click Start", cx, cy, 15, MutedTextBrush);
            return;
        }

        var snap = _snapshot;
        int n = snap.Philosophers.Length;

        var tableBorderPen = snap.DeadlockOccurred
            ? DeadlockTablePen
            : snap.LivelockOccurred ? LivelockTablePen : TablePen;

        context.DrawEllipse(
            TableBrush,
            tableBorderPen,
            new Point(cx, cy),
            tableRadius,
            tableRadius);

        // Compute philosopher positions
        var philPositions = new Point[n];
        for (int i = 0; i < n; i++)
        {
            double angle = -Math.PI / 2 + 2 * Math.PI * i / n;
            philPositions[i] = new Point(
                cx + philRadius * Math.Cos(angle),
                cy + philRadius * Math.Sin(angle));
        }

        // Draw forks (fork i sits between philosopher i-1 and philosopher i)
        double forkInner = tableRadius * 0.68;
        double forkOuter = tableRadius * 0.92;
        var forkAnchors = new Point[n];
        for (int i = 0; i < n; i++)
        {
            double angle = -Math.PI / 2 + 2 * Math.PI * (i - 0.5) / n;
            double cos = Math.Cos(angle);
            double sin = Math.Sin(angle);
            var p1 = new Point(cx + forkInner * cos, cy + forkInner * sin);
            var p2 = new Point(cx + forkOuter * cos, cy + forkOuter * sin);
            forkAnchors[i] = p1;

            int? owner = snap.ForkOwners[i];
            if (owner is int ownerId && ownerId >= 0 && ownerId < n)
            {
                var ownerPos = philPositions[ownerId];
                var ownerState = snap.Philosophers[ownerId].State;
                var pen = ownerState switch
                {
                    PhilosopherState.Eating => EatingForkPen,
                    PhilosopherState.CleaningFirst => CleaningForkPen,
                    _ => HeldForkPen,
                };
                context.DrawLine(pen, p1, ownerPos);
            }
            else
            {
                context.DrawLine(FreeForkPen, p1, p2);
            }
        }

        // Draw dashed gray line when a Hungry philosopher holds left fork and waits for right fork
        for (int i = 0; i < n; i++)
        {
            int rightForkIdx = (i + 1) % n;
            if (snap.Philosophers[i].State == PhilosopherState.Hungry &&
                snap.ForkOwners[i] == i &&
                snap.ForkOwners[rightForkIdx] != i)
            {
                context.DrawLine(WaitingForkPen, philPositions[i], forkAnchors[rightForkIdx]);
            }
        }

        // Draw philosophers + starvation halo/ring
        double nodeRadius = Math.Clamp(philRadius * Math.PI / n * 0.72, 7, 26);
        for (int i = 0; i < n; i++)
        {
            var p = snap.Philosophers[i];
            var pos = philPositions[i];

            double normalizedWaitMs = p.CurrentWaitMs * snap.SpeedMultiplier;
            if (normalizedWaitMs > 10)
            {
                double progress = Math.Clamp(normalizedWaitMs / StarvationCriticalMs, 0, 1);
                double ringR = nodeRadius + 4.5;

                if (progress >= 0.999)
                {
                    context.DrawEllipse(StarvingHaloBrush, StarvingCriticalPen, pos, ringR, ringR);
                }
                else
                {
                    context.DrawEllipse(null, StarvingTrackPen, pos, ringR, ringR);
                    DrawProgressArc(context, pos, ringR, progress, StarvingArcPen);
                }
            }

            var fill = p.State switch
            {
                PhilosopherState.Thinking => ThinkingBrush,
                PhilosopherState.Hungry => HungryBrush,
                PhilosopherState.CleaningFirst => CleaningBrush,
                PhilosopherState.Eating => EatingBrush,
                _ => MutedTextBrush,
            };

            context.DrawEllipse(fill, NodeBorderPen, pos, nodeRadius, nodeRadius);

            if (nodeRadius >= 15)
            {
                DrawCenteredText(context, p.Id.ToString(CultureInfo.InvariantCulture), pos.X, pos.Y - 6, 11, TextBrush);
                DrawCenteredText(context, p.MealsEaten.ToString(CultureInfo.InvariantCulture), pos.X, pos.Y + 7, 9, TextBrush);
            }
            else if (nodeRadius >= 10)
            {
                DrawCenteredText(context, p.Id.ToString(CultureInfo.InvariantCulture), pos.X, pos.Y, 9, TextBrush);
            }

            if (normalizedWaitMs >= StarvationCriticalMs)
            {
                double badgeR = Math.Clamp(nodeRadius * 0.45, 6.5, 11);
                var badgeCenter = new Point(pos.X + nodeRadius * 0.72, pos.Y - nodeRadius * 0.72);
                DrawSkullBadge(context, badgeCenter, badgeR);
            }
        }

        // Center status text
        DrawCenteredText(context, snap.StrategyName, cx, cy - 16, 15, TextBrush);
        if (snap.DeadlockOccurred)
        {
            DrawCenteredText(context, "DEADLOCK!", cx, cy + 8, 18, DangerTextBrush);
        }
        else if (snap.LivelockOccurred)
        {
            DrawCenteredText(context, "LIVELOCK!", cx, cy + 8, 18, WarningTextBrush);
        }
        else if (!snap.IsRunning)
        {
            DrawCenteredText(context, "STOPPED", cx, cy + 8, 13, MutedTextBrush);
        }
        else
        {
            DrawCenteredText(
                context,
                string.Create(CultureInfo.InvariantCulture, $"Eating: {snap.ConcurrentEaters} / {n}  ({snap.SpeedMultiplier:0.##}x)"),
                cx,
                cy + 8,
                13,
                MutedTextBrush);
        }
    }

    private static void DrawProgressArc(DrawingContext context, Point center, double radius, double progress, IPen pen)
    {
        double startAngle = -Math.PI / 2;
        double sweepAngle = progress * 2 * Math.PI;
        double endAngle = startAngle + sweepAngle;

        var startPoint = new Point(center.X + radius * Math.Cos(startAngle), center.Y + radius * Math.Sin(startAngle));
        var endPoint = new Point(center.X + radius * Math.Cos(endAngle), center.Y + radius * Math.Sin(endAngle));

        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            ctx.BeginFigure(startPoint, isFilled: false);
            ctx.ArcTo(endPoint, new Size(radius, radius), 0, isLargeArc: sweepAngle > Math.PI, SweepDirection.Clockwise);
        }

        context.DrawGeometry(null, pen, geometry);
    }

    private static void DrawLegend(DrawingContext context)
    {
        (string Label, IBrush Brush)[] items =
        [
            ("Thinking", ThinkingBrush),
            ("Hungry", HungryBrush),
            ("CleaningFirst", CleaningBrush),
            ("Eating", EatingBrush),
            ("Starving (red ring)", StarvingRingBrush),
        ];

        double x = 16;
        double y = 16;
        foreach (var (label, brush) in items)
        {
            if (label.StartsWith("Starving", StringComparison.Ordinal))
                context.DrawEllipse(StarvingHaloBrush, new Pen(brush, 2), new Point(x + 6, y + 7), 5.5, 5.5);
            else
                context.DrawEllipse(brush, null, new Point(x + 6, y + 7), 5.5, 5.5);

            var ft = CreateText(label, 12, MutedTextBrush);
            context.DrawText(ft, new Point(x + 18, y));
            y += 22;
        }

        // Line indicator for waiting on 2nd fork
        context.DrawLine(WaitingForkPen, new Point(x, y + 7), new Point(x + 13, y + 7));
        context.DrawText(CreateText("Waiting for 2nd fork", 12, MutedTextBrush), new Point(x + 18, y));
        y += 22;

        // Skull badge indicator for fully starved philosopher
        DrawSkullBadge(context, new Point(x + 6, y + 7), 7);
        context.DrawText(CreateText("Starved (100%)", 12, MutedTextBrush), new Point(x + 18, y));
    }

    private static void DrawSkullBadge(DrawingContext context, Point center, double r)
    {
        context.DrawEllipse(SkullBadgeBrush, SkullBadgePen, center, r, r);

        // Minimalist vector skull: cranium + jaw + eyes
        double headRx = r * 0.56;
        double headRy = r * 0.46;
        var headCenter = new Point(center.X, center.Y - r * 0.12);
        context.DrawEllipse(SkullBoneBrush, null, headCenter, headRx, headRy);

        double jawW = r * 0.62;
        double jawH = r * 0.34;
        context.FillRectangle(
            SkullBoneBrush,
            new Rect(center.X - jawW / 2, center.Y + r * 0.16, jawW, jawH));

        double eyeR = Math.Max(1.1, r * 0.16);
        double eyeDx = r * 0.22;
        double eyeY = center.Y - r * 0.10;
        context.DrawEllipse(SkullEyeBrush, null, new Point(center.X - eyeDx, eyeY), eyeR, eyeR);
        context.DrawEllipse(SkullEyeBrush, null, new Point(center.X + eyeDx, eyeY), eyeR, eyeR);
    }

    private static void DrawCenteredText(DrawingContext context, string text, double cx, double cy, double fontSize, IBrush brush)
    {
        var ft = CreateText(text, fontSize, brush);
        context.DrawText(ft, new Point(cx - ft.Width / 2, cy - ft.Height / 2));
    }

    private static FormattedText CreateText(string text, double fontSize, IBrush brush) =>
        new(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Typeface.Default, fontSize, brush);
}
