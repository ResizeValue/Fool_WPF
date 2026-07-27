using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace Fool_WPF
{
    class Card : IComparable<Card>
    {
        public event Card_Select Card_Select;

        int index, suit;

        Image img;
        Border bord;

        bool Useble = false;
        public Card(int ind, int sui, Image img)
        {
            index = ind;
            suit = sui;
            bord = new Border();
            SetStandartSettings();
            this.img = new Image();
            this.img.Source = img.Source;
            ImageBrush imgBrush = new ImageBrush();
            imgBrush.ImageSource = img.Source;
            bord.Background = imgBrush;
            Panel.SetZIndex(bord, 99);
        }

        public void SetStandartSettings()
        {
            bord.Width = 100;
            bord.Height = 150;
            bord.MouseLeftButtonDown += Bord_MouseLeftButtonDown;
            // No outline: the card art carries its own chamfered frame, and a rectangular
            // border drawn around it read as a second edge of the wrong shape.
            bord.BorderThickness = new Thickness(0);
            bord.HorizontalAlignment = HorizontalAlignment.Center;
            bord.VerticalAlignment = VerticalAlignment.Bottom;
            bord.SnapsToDevicePixels = true;
        }

        public bool isTrump(int trump)
        {
            if (suit == trump)
                return true;
            return false;
        }

        private void Bord_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if(Useble)
            {
                Card_Select?.Invoke(this);
            }
        }

        public void Remove_Table_Animations()
        {
            bord.MouseEnter -= Bord_MouseEnter;
            bord.MouseLeave -= Bord_MouseLeave;
        }

        public void Add_Table_Animations()
        {
            bord.MouseEnter += Bord_MouseEnter;
            bord.MouseLeave += Bord_MouseLeave;
            bord.BorderThickness = new Thickness(1);
        }
        public void Play_BackAnimation()
        {
            ThicknessAnimation ta = new ThicknessAnimation(new Thickness(1), TimeSpan.FromSeconds(0.1), FillBehavior.HoldEnd);
            bord.BeginAnimation(Border.BorderThicknessProperty, ta);
        }
        public void Play_StartAnimation()
        {
            ThicknessAnimation ta = new ThicknessAnimation(new Thickness(3), TimeSpan.FromSeconds(0.1), FillBehavior.HoldEnd);
            bord.BeginAnimation(Border.BorderThicknessProperty, ta);
        }
        /// <summary>
        /// Show card state as a glow around the art. Pass null to clear it. The border itself
        /// stays invisible - the chamfered frame drawn into the card image is the card's edge.
        /// </summary>
        public void Set_Glow(Color? colour, double blur = 26, double opacity = 0.95)
        {
            bord.Effect = colour.HasValue ? Card_Fx.Glow(colour.Value, blur, opacity) : null;
        }

        /// <summary>
        /// Drop every running or held animation and per-card effect on the border.
        ///
        /// The hand hover storyboard animates Width, Height, BorderThickness and ZIndex and
        /// holds the final value. Animated values outrank both style setters and local values,
        /// so a card that left the hand mid-hover kept its enlarged size and glow on the table
        /// and covered whatever beat it. Assigning a new Style is not enough - the animations
        /// have to be cleared explicitly.
        /// </summary>
        public void Reset_Visual()
        {
            bord.BeginAnimation(FrameworkElement.WidthProperty, null);
            bord.BeginAnimation(FrameworkElement.HeightProperty, null);
            bord.BeginAnimation(Border.BorderThicknessProperty, null);
            bord.BeginAnimation(Panel.ZIndexProperty, null);
            bord.BeginAnimation(UIElement.OpacityProperty, null);
            bord.Effect = null;
            bord.Opacity = 1;
        }
        private void Bord_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
        {
            Play_BackAnimation();
        }

        private void Bord_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
        {
            Play_StartAnimation();
        }

        public void setAnims()
        {
            bord.MouseEnter += Bord_MouseEnter1;
            bord.MouseLeave += Bord_MouseLeave1;
        }

        public void delAnims()
        {
            bord.MouseEnter -= Bord_MouseEnter1;
            bord.MouseLeave -= Bord_MouseLeave1;
        }

        private void Bord_MouseLeave1(object sender, System.Windows.Input.MouseEventArgs e)
        {
            Storyboard sb = new Storyboard();
            ThicknessAnimation ta = new ThicknessAnimation(new Thickness(1), TimeSpan.FromSeconds(0.1), FillBehavior.HoldEnd);
            DoubleAnimation db = new DoubleAnimation(150, TimeSpan.FromSeconds(0.3), FillBehavior.HoldEnd);
            DoubleAnimation db1 = new DoubleAnimation(100, TimeSpan.FromSeconds(0.3), FillBehavior.HoldEnd);
            Int32Animation ia = new Int32Animation(99, TimeSpan.FromSeconds(0), FillBehavior.HoldEnd);
            sb.Children.Add(ta);
            Storyboard.SetTargetProperty(ta, new PropertyPath(Border.BorderThicknessProperty));
            sb.Children.Add(db);
            Storyboard.SetTargetProperty(db, new PropertyPath(Border.HeightProperty));
            sb.Children.Add(db1);
            Storyboard.SetTargetProperty(db1, new PropertyPath(Border.WidthProperty));
            sb.Children.Add(ia);
            Storyboard.SetTargetProperty(ia, new PropertyPath(Panel.ZIndexProperty));
            sb.FillBehavior = FillBehavior.HoldEnd;
            bord.BeginStoryboard(sb);
        }

        private void Bord_MouseEnter1(object sender, System.Windows.Input.MouseEventArgs e)
        {
            DoubleAnimation dw = new DoubleAnimation(160, TimeSpan.FromSeconds(0.3));
            DoubleAnimation dh = new DoubleAnimation(110, TimeSpan.FromSeconds(0.3));
            ThicknessAnimation dt = new ThicknessAnimation(new Thickness(3), TimeSpan.FromSeconds(0.3));
            Panel.SetZIndex(bord, 100);

            bord.BeginAnimation(Border.HeightProperty, dw);
            bord.BeginAnimation(Border.WidthProperty, dh);
            bord.BeginAnimation(Border.BorderThicknessProperty, dt);
        }

        public Style Style
        {
            set
            {
                Style sty = new Style();
                sty = value;
                bord.Style = sty;
            }
        }
        public Image Img
        {
            get => img;
            set
            {
                img = value;
            }
        }
        public void Show_Image()
        {
            ImageBrush imgBrush = new ImageBrush();
            imgBrush.ImageSource = img.Source;
            bord.Background = imgBrush;
        }
        public bool Use
        {
            get => Useble;
            set
            {
                Useble = value;
            }
        }
        public int Index
        {
            get => index;
            set
            {
                index = value;
            }
        }

        public void set_BackImage()
        {
            ImageBrush imgBrush = new ImageBrush();
            imgBrush.ImageSource = Card_Images.Back();
            bord.Background = imgBrush;
        }

        public int SortByindAscending(int ind1, int ind2)
        {
            return ind1.CompareTo(ind2);
        }
        public void ReSize_Width(double val)
        {
            Bord.Width = Bord.Width-val;
        }
 
        
        public int CompareTo(Card other)
        {
            if (other == null)
                return 1;

            else
                return this.index.CompareTo(other.index);
        }
        public void SetLocation(double x, double y, Canvas field)
        {
            field.Children.Add(bord);
            DoubleAnimation dx = new DoubleAnimation(0,x, TimeSpan.FromSeconds(0.2));
            DoubleAnimation dy = new DoubleAnimation(0,y, TimeSpan.FromSeconds(0.2));
            bord.BeginAnimation(Canvas.LeftProperty, dx);
            bord.BeginAnimation(Canvas.TopProperty, dy);
        }
        public Border Bord
        {
            get => bord;
        }

        public int Suit
        {
            get => suit;
            set
            {
                suit = value;
            }
        }
    }
}
