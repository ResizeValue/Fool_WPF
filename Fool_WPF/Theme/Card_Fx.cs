using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace Fool_WPF
{
    /// <summary>
    /// Card motion and table effects. The original animated straight lines with linear timing
    /// and drove game flow off the Completed callbacks; here the movement is cosmetic and eased,
    /// cards arc rather than slide, and the callback is optional.
    /// </summary>
    static class Card_Fx
    {
        public static readonly Duration Deal = TimeSpan.FromSeconds(0.42);
        public static readonly Duration Play = TimeSpan.FromSeconds(0.34);
        public static readonly Duration Sweep = TimeSpan.FromSeconds(0.5);

        static IEasingFunction Out => new CubicEase { EasingMode = EasingMode.EaseOut };
        static IEasingFunction InOut => new CubicEase { EasingMode = EasingMode.EaseInOut };

        public static DropShadowEffect Glow(Color c, double blur, double opacity)
        {
            DropShadowEffect e = new DropShadowEffect
            {
                Color = c,
                BlurRadius = blur,
                ShadowDepth = 0,
                Opacity = opacity
            };
            e.Freeze();
            return e;
        }

        /// <summary>
        /// Fly a card from where it currently sits to a target, arcing through the air and
        /// rolling slightly. Set <paramref name="lift"/> to 0 for a flat slide.
        /// </summary>
        public static void Fly(Border card, Point from, Point to, Duration d,
                               double lift = 46, double spin = 0, Action done = null)
        {
            Canvas.SetLeft(card, from.X);
            Canvas.SetTop(card, from.Y);

            DoubleAnimation x = new DoubleAnimation(from.X, to.X, d) { EasingFunction = InOut };

            // Two-stage vertical move gives the arc: up over the midpoint, then down onto target.
            DoubleAnimationUsingKeyFrames y = new DoubleAnimationUsingKeyFrames { Duration = d };
            double apex = Math.Min(from.Y, to.Y) - lift;
            y.KeyFrames.Add(new EasingDoubleKeyFrame(from.Y, KeyTime.FromPercent(0)));
            if (lift > 0)
                y.KeyFrames.Add(new EasingDoubleKeyFrame(apex, KeyTime.FromPercent(0.5),
                    new CubicEase { EasingMode = EasingMode.EaseOut }));
            y.KeyFrames.Add(new EasingDoubleKeyFrame(to.Y, KeyTime.FromPercent(1),
                new CubicEase { EasingMode = EasingMode.EaseIn }));

            if (done != null)
                x.Completed += (s, e) => done();

            if (spin != 0)
            {
                RotateTransform rot = new RotateTransform();
                card.RenderTransformOrigin = new Point(0.5, 0.5);
                card.RenderTransform = rot;
                DoubleAnimation r = new DoubleAnimation(0, spin, d) { EasingFunction = Out };
                rot.BeginAnimation(RotateTransform.AngleProperty, r);
            }

            card.BeginAnimation(Canvas.LeftProperty, x);
            card.BeginAnimation(Canvas.TopProperty, y);
        }

        /// <summary>Card spinning out of the deck onto a hand.</summary>
        public static void DealIn(Border card, Point from, Point to, Action done = null)
        {
            Fly(card, from, to, Deal, 30, 360, done);
        }

        /// <summary>
        /// Ring-and-spark burst, used where a card lands or is beaten. Draws into a canvas and
        /// cleans itself up, so callers do not have to track anything.
        /// </summary>
        public static void Impact(Canvas host, Point at, Color colour, double scale = 1)
        {
            if (host == null) return;

            Path ring = new Path
            {
                Data = new EllipseGeometry(new Point(0, 0), 26 * scale, 26 * scale),
                Stroke = new SolidColorBrush(colour),
                StrokeThickness = 2.5,
                IsHitTestVisible = false,
                Effect = Glow(colour, 18, 0.9)
            };
            ScaleTransform st = new ScaleTransform(0.3, 0.3);
            ring.RenderTransform = st;
            Canvas.SetLeft(ring, at.X);
            Canvas.SetTop(ring, at.Y);
            Panel.SetZIndex(ring, 4000);
            host.Children.Add(ring);

            Duration d = TimeSpan.FromSeconds(0.45);
            DoubleAnimation grow = new DoubleAnimation(0.3, 2.4, d) { EasingFunction = Out };
            DoubleAnimation fade = new DoubleAnimation(0.95, 0, d) { EasingFunction = Out };
            fade.Completed += (s, e) => host.Children.Remove(ring);
            st.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
            st.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
            ring.BeginAnimation(UIElement.OpacityProperty, fade);

            // sparks
            Random rnd = new Random(at.GetHashCode() ^ Environment.TickCount);
            for (int i = 0; i < 7; i++)
            {
                double ang = rnd.NextDouble() * Math.PI * 2;
                double dist = (34 + rnd.NextDouble() * 42) * scale;

                Line spark = new Line
                {
                    X1 = 0,
                    Y1 = 0,
                    X2 = Math.Cos(ang) * 9,
                    Y2 = Math.Sin(ang) * 9,
                    Stroke = new SolidColorBrush(colour),
                    StrokeThickness = 2,
                    IsHitTestVisible = false
                };
                TranslateTransform tt = new TranslateTransform();
                spark.RenderTransform = tt;
                Canvas.SetLeft(spark, at.X);
                Canvas.SetTop(spark, at.Y);
                Panel.SetZIndex(spark, 4000);
                host.Children.Add(spark);

                Duration sd = TimeSpan.FromSeconds(0.35 + rnd.NextDouble() * 0.25);
                tt.BeginAnimation(TranslateTransform.XProperty,
                    new DoubleAnimation(0, Math.Cos(ang) * dist, sd) { EasingFunction = Out });
                tt.BeginAnimation(TranslateTransform.YProperty,
                    new DoubleAnimation(0, Math.Sin(ang) * dist, sd) { EasingFunction = Out });

                DoubleAnimation sf = new DoubleAnimation(1, 0, sd);
                Line captured = spark;
                sf.Completed += (s, e) => host.Children.Remove(captured);
                spark.BeginAnimation(UIElement.OpacityProperty, sf);
            }
        }

        /// <summary>Quick shake, for an illegal move.</summary>
        public static void Refuse(UIElement el)
        {
            TranslateTransform tt = el.RenderTransform as TranslateTransform;
            if (tt == null)
            {
                tt = new TranslateTransform();
                el.RenderTransform = tt;
            }
            DoubleAnimationUsingKeyFrames k = new DoubleAnimationUsingKeyFrames
            {
                Duration = TimeSpan.FromSeconds(0.3)
            };
            double[] steps = { 0, -7, 6, -4, 2, 0 };
            for (int i = 0; i < steps.Length; i++)
                k.KeyFrames.Add(new EasingDoubleKeyFrame(steps[i],
                    KeyTime.FromPercent(i / (double)(steps.Length - 1))));
            tt.BeginAnimation(TranslateTransform.XProperty, k);
        }

        /// <summary>Steady breathing glow, used to mark the trump card and the active seat.</summary>
        public static void Breathe(UIElement el, Color colour, double low = 0.25, double high = 0.75)
        {
            DropShadowEffect fx = new DropShadowEffect
            {
                Color = colour,
                BlurRadius = 30,
                ShadowDepth = 0,
                Opacity = low
            };
            el.Effect = fx;

            DoubleAnimation a = new DoubleAnimation(low, high, TimeSpan.FromSeconds(1.6))
            {
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = InOut
            };
            fx.BeginAnimation(DropShadowEffect.OpacityProperty, a);
        }

        /// <summary>Fade a piece of text in and drift it upward, for score popups.</summary>
        public static void FloatText(Canvas host, Point at, string text, Color colour, double size = 20)
        {
            if (host == null) return;

            TextBlock tb = new TextBlock
            {
                Text = text,
                Foreground = new SolidColorBrush(colour),
                FontSize = size,
                FontWeight = FontWeights.Bold,
                IsHitTestVisible = false,
                Effect = Glow(colour, 14, 0.8)
            };
            try
            {
                tb.FontFamily = (FontFamily)Application.Current.FindResource("Font.Head");
            }
            catch (ResourceReferenceKeyNotFoundException) { }

            Canvas.SetLeft(host == null ? tb : tb, at.X);
            Canvas.SetTop(tb, at.Y);
            Panel.SetZIndex(tb, 4200);
            host.Children.Add(tb);

            Duration d = TimeSpan.FromSeconds(0.9);
            TranslateTransform tt = new TranslateTransform();
            tb.RenderTransform = tt;
            tt.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(0, -46, d) { EasingFunction = Out });

            DoubleAnimationUsingKeyFrames fade = new DoubleAnimationUsingKeyFrames { Duration = d };
            fade.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromPercent(0)));
            fade.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromPercent(0.18)));
            fade.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromPercent(0.6)));
            fade.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromPercent(1)));
            fade.Completed += (s, e) => host.Children.Remove(tb);
            tb.BeginAnimation(UIElement.OpacityProperty, fade);
        }
    }
}
