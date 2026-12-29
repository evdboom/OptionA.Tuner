using Microsoft.AspNetCore.Components;

namespace OptionA.Tuner.Components
{
    public partial class TuningGauge
    {
        [Parameter] public double CentsOffset { get; set; }
        [Parameter] public bool IsActive { get; set; }

        private record TickMark(double X1, double Y1, double X2, double Y2, bool IsMajor);

        // Pre-computed ticks
        private static readonly List<TickMark> _ticks = GenerateTicks();

        // Map cents (-50 to +50) to angle (-90° to +90°)
        private double NeedleAngle => IsActive ? CentsOffset * 90.0 / 50.0 : 0;

        private string CentsColorClass
        {
            get
            {
                var abs = Math.Abs(CentsOffset);
                if (abs <= 5) return "intune";
                if (abs <= 15) return "warning";
                return CentsOffset < 0 ? "flat" : "sharp";
            }
        }

        private static List<TickMark> GenerateTicks()
        {
            var ticks = new List<TickMark>();
            const double cx = 150, cy = 160, innerR = 108, outerR = 120;
            const double majorInnerR = 104;

            // Ticks at every 10 cents: -50, -40, ..., 0, ..., 40, 50
            for (int cents = -50; cents <= 50; cents += 5)
            {
                var isMajor = cents % 10 == 0;
                // Map cents to angle: -50 => -90°, 0 => 0°, 50 => 90°
                var angleDeg = cents * 90.0 / 50.0 - 90.0; // offset so 0° is up
                var angleRad = angleDeg * Math.PI / 180.0;

                var r1 = isMajor ? majorInnerR : innerR;

                var x1 = cx + r1 * Math.Cos(angleRad);
                var y1 = cy + r1 * Math.Sin(angleRad);
                var x2 = cx + outerR * Math.Cos(angleRad);
                var y2 = cy + outerR * Math.Sin(angleRad);

                ticks.Add(new TickMark(x1, y1, x2, y2, isMajor));
            }

            return ticks;
        }
    }
}