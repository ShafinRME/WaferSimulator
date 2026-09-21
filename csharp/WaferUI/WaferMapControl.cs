using System.ComponentModel;
using System.Drawing.Drawing2D;
using WaferCore;

namespace WaferUI;

/// <summary>
/// Custom-drawn wafer map: a round wafer with one square cell per scan point.
/// </summary>
public class WaferMapControl : Control
{
    private WaferResult? _result;

    public WaferMapControl()
    {
        // We paint everything ourselves, into an off-screen buffer, to avoid flicker.
        SetStyle(ControlStyles.UserPaint
               | ControlStyles.AllPaintingInWmPaint
               | ControlStyles.OptimizedDoubleBuffer
               | ControlStyles.ResizeRedraw, true);
        BackColor = Color.White;
    }

    /// <summary>The wafer to display, or null for an empty map.</summary>
    [Browsable(false)]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public WaferResult? Result
    {
        get => _result;
        set
        {
            _result = value;
            Invalidate();       // "my picture is out of date, please repaint me"
        }
    }

        // Fixed color scale: the same color always means the same deflection,
    // so different wafers can be compared by eye.
    public const double ScaleMinMicrons = -30.0;
    public const double ScaleMaxMicrons = 30.0;
    private const float LegendWidth = 90f;

    private static readonly Color LowColor  = Color.FromArgb(40, 80, 220);   // blue
    private static readonly Color MidColor  = Color.FromArgb(60, 190, 90);   // green
    private static readonly Color HighColor = Color.FromArgb(225, 50, 50);   // red

    private static Color ColorFor(double deflectionMicrons)
    {
        double t = (deflectionMicrons - ScaleMinMicrons) / (ScaleMaxMicrons - ScaleMinMicrons);
        t = Math.Clamp(t, 0.0, 1.0);    // values outside the scale get the end colors

        return t < 0.5
            ? Lerp(LowColor, MidColor, t * 2)
            : Lerp(MidColor, HighColor, (t - 0.5) * 2);
    }

    // Linear interpolation between two colors: t = 0 gives a, t = 1 gives b.
    private static Color Lerp(Color a, Color b, double t) => Color.FromArgb(
        (int)Math.Round(a.R + (b.R - a.R) * t),
        (int)Math.Round(a.G + (b.G - a.G) * t),
        (int)Math.Round(a.B + (b.B - a.B) * t));

    private void DrawLegend(Graphics g)
    {
        if (Height < 140)
            return;                                   // too small for a legend

        float barX = Width - LegendWidth + 10;
        var bar = new RectangleF(barX, 40f, 18f, Height - 60f);

        // Top = highest value (red), bottom = lowest (blue)
        using (var brush = new LinearGradientBrush(bar, HighColor, LowColor, LinearGradientMode.Vertical))
        {
            brush.InterpolationColors = new ColorBlend
            {
                Colors = new[] { HighColor, MidColor, LowColor },
                Positions = new[] { 0f, 0.5f, 1f }
            };
            g.FillRectangle(brush, bar);
        }

        using (var pen = new Pen(Color.FromArgb(70, 70, 70)))
            g.DrawRectangle(pen, bar.X, bar.Y, bar.Width, bar.Height);

        using var textBrush = new SolidBrush(ForeColor);
        float labelX = barX + 24f;
        g.DrawString("um", Font, textBrush, barX, 12f);
        g.DrawString($"+{ScaleMaxMicrons:F0}", Font, textBrush, labelX, bar.Top - 8f);
        g.DrawString("0", Font, textBrush, labelX, bar.Top + bar.Height / 2f - 8f);
        g.DrawString($"{ScaleMinMicrons:F0}", Font, textBrush, labelX, bar.Bottom - 8f);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);

        // Layout: a 30 px caption strip on top, the wafer centered in the rest.
                float usable = Math.Min(Width - LegendWidth, Height - 30);
        if (usable < 80)
            return;                                   // too small to draw anything useful

        float radiusPx = usable / 2f - 8f;
                float cx = (Width - LegendWidth) / 2f;
        float cy = 30f + (Height - 30f) / 2f;
        float scale = radiusPx / (float)WaferScanner.WaferRadiusMm;   // pixels per mm

        var disc = new RectangleF(cx - radiusPx, cy - radiusPx, 2 * radiusPx, 2 * radiusPx);

        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var discBrush = new SolidBrush(Color.FromArgb(240, 240, 240)))
            g.FillEllipse(discBrush, disc);

        if (_result != null)
        {
            // Clip to the wafer circle so the edge cells don't stick out.
            using var clip = new GraphicsPath();
            clip.AddEllipse(disc);
            g.SetClip(clip);
            g.SmoothingMode = SmoothingMode.None;     // crisp cells, no seams between them

            float cell = (float)WaferScanner.StepMm * scale + 1f;   // +1 px avoids hairline gaps
            using var cellBrush = new SolidBrush(Color.Black);

            foreach (var p in _result.Points)
            {
                float px = cx + (float)p.X * scale;
                float py = cy - (float)p.Y * scale;   // screen Y grows downward, wafer Y grows upward
                cellBrush.Color = ColorFor(p.DeflectionMicrons);
                g.FillRectangle(cellBrush, px - cell / 2f, py - cell / 2f, cell, cell);
            }

            g.ResetClip();
            g.SmoothingMode = SmoothingMode.AntiAlias;
        }

        // Outline, then the alignment notch at the bottom edge
        using (var pen = new Pen(Color.FromArgb(70, 70, 70), 2f))
        {
            g.DrawEllipse(pen, disc);

            const float notchR = 6f;
            var notch = new RectangleF(cx - notchR, cy + radiusPx - notchR, 2 * notchR, 2 * notchR);
            using (var bg = new SolidBrush(BackColor))
                g.FillEllipse(bg, notch);
            g.DrawArc(pen, notch, 180, 180);          // only the half that lies inside the wafer
        }

               DrawLegend(g);

        // Caption
        using var textBrush = new SolidBrush(ForeColor);
        if (_result != null)
        {
            g.DrawString(
                $"{_result.WaferId}    bow {_result.BowMicrons:F1} um    {_result.Points.Count} points",
                Font, textBrush, 8, 6);
        }
        else
        {
            using var center = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            };
            g.DrawString("No wafer scanned yet", Font, Brushes.Gray, new PointF(cx, cy), center);
        }
    }
}