using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using System;
using System.Collections.Generic;

namespace EmoTracker.Mobile
{
    /// <summary>
    /// Touch zoom and pan for the map tab.
    ///
    ///   one finger drag   - pan (when zoomed in)
    ///   two fingers       - pinch zoom around the fingers
    ///   double tap        - zoom in at that point, or back out when zoomed
    ///   tap               - <see cref="MapTapped"/>, with the element under the
    ///                       finger (a map location opens the location sheet)
    ///   press and hold    - <see cref="MapHeld"/> (the touch right click)
    ///   mouse wheel       - zoom (emulator / mouse users)
    ///
    /// The child is arranged at the host's size and scaled with a render
    /// transform, so the map stays as sharp as its source image and hit
    /// testing follows the transform.
    /// </summary>
    public class ZoomPanHost : Border
    {
        const double MaxScale = 6;
        const double DoubleTapZoom = 2.5;
        const double TapSlop = 10;              // dp a finger may move and still tap
        static readonly TimeSpan DoubleTapTime = TimeSpan.FromMilliseconds(300);
        const double DoubleTapSlop = 40;

        readonly Dictionary<long, Point> mPointers = new Dictionary<long, Point>();
        readonly Dictionary<long, IPointer> mPointerObjects = new Dictionary<long, IPointer>();

        double mScale = 1;
        Vector mOffset;

        // Gesture in progress
        bool mMoved;
        Point mPressPoint;
        object mPressSource;
        double mPinchStartDistance;
        double mPinchStartScale;
        Point mPinchContentPoint;
        bool mWasMultiTouch;

        // Previous tap, for double tap on empty map
        DateTime mLastTapTime;
        Point mLastTapPoint;

        /// <summary>A tap: the element under the finger, and the point in host coordinates.</summary>
        public event Action<object, Point> MapTapped;

        /// <summary>Press and hold on the map (the touch right click): the element under the finger.</summary>
        public event Action<object> MapHeld;

        readonly Avalonia.Threading.DispatcherTimer mHoldTimer = new Avalonia.Threading.DispatcherTimer { Interval = TouchHold.HoldTime };

        public ZoomPanHost()
        {
            ClipToBounds = true;
            mHoldTimer.Tick += (_, _) =>
            {
                mHoldTimer.Stop();
                if (mPointers.Count != 1 || mMoved || mWasMultiTouch)
                    return;
                // The release must not also count as a tap.
                mMoved = true;
                MobileFeedback.LongPress();
                MapHeld?.Invoke(mPressSource);
            };
            // A background makes empty map areas hit-testable.
            Background = Brushes.Transparent;

            // Tunnel so the gesture is seen before (and regardless of) the map's
            // own handlers.
            AddHandler(PointerPressedEvent, OnPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
            AddHandler(PointerMovedEvent, OnMoved, RoutingStrategies.Tunnel, handledEventsToo: true);
            AddHandler(PointerReleasedEvent, OnReleased, RoutingStrategies.Tunnel, handledEventsToo: true);
            AddHandler(PointerCaptureLostEvent, (_, e) => Forget(e.Pointer.Id), RoutingStrategies.Bubble, handledEventsToo: true);
            AddHandler(PointerWheelChangedEvent, OnWheel, RoutingStrategies.Tunnel, handledEventsToo: true);
        }

        /// <summary>Back to the whole map, e.g. when switching maps.</summary>
        public void ResetZoom()
        {
            mScale = 1;
            mOffset = default;
            mPointers.Clear();
            mPointerObjects.Clear();
            ApplyTransform();
        }

        protected override void OnSizeChanged(SizeChangedEventArgs e)
        {
            base.OnSizeChanged(e);
            ClampAndApply();
        }

        void OnPressed(object sender, PointerPressedEventArgs e)
        {
            var p = e.GetPosition(this);
            DropStalePointers(e.Pointer);
            mPointers[e.Pointer.Id] = p;
            mPointerObjects[e.Pointer.Id] = e.Pointer;

            if (mPointers.Count == 1)
            {
                mMoved = false;
                mWasMultiTouch = false;
                mPressPoint = p;
                mPressSource = e.Source;
                mHoldTimer.Stop();
                mHoldTimer.Start();
            }
            else if (mPointers.Count == 2)
            {
                mWasMultiTouch = true;
                mHoldTimer.Stop();
                StartPinch();
                // Keep receiving both fingers even if they leave the element
                // they landed on.
                e.Pointer.Capture(this);
            }
        }

        void Forget(long id)
        {
            mPointers.Remove(id);
            mPointerObjects.Remove(id);
        }

        void OnMoved(object sender, PointerEventArgs e)
        {
            if (!mPointers.ContainsKey(e.Pointer.Id))
                return;
            if (mPointers.Count >= 2)
                DropStalePointers(e.Pointer);

            var p = e.GetPosition(this);
            var previous = mPointers[e.Pointer.Id];
            mPointers[e.Pointer.Id] = p;

            if (mPointers.Count >= 2)
            {
                UpdatePinch();
                e.Handled = true;
                return;
            }

            if (!mMoved && Distance(p, mPressPoint) > TapSlop)
            {
                mMoved = true;
                mHoldTimer.Stop();
                e.Pointer.Capture(this);
            }

            if (mMoved)
            {
                if (mScale > 1)
                {
                    mOffset += p - previous;
                    ClampAndApply();
                }
                e.Handled = true;
            }
        }

        void OnReleased(object sender, PointerReleasedEventArgs e)
        {
            if (!mPointers.ContainsKey(e.Pointer.Id))
                return;
            Forget(e.Pointer.Id);
            mHoldTimer.Stop();

            if (mPointers.Count == 1)
            {
                // Pinch ended with one finger still down: continue as a pan
                // from where that finger is now, without a jump.
                mMoved = true;
                return;
            }

            if (mPointers.Count > 0)
                return;

            if (ReferenceEquals(e.Pointer.Captured, this))
                e.Pointer.Capture(null);

            if (mMoved || mWasMultiTouch)
            {
                e.Handled = true;
                return;
            }

            var p = e.GetPosition(this);
            bool isLocation = MapTapped != null && MobileShellView.IsMapLocation(mPressSource);
            var now = DateTime.UtcNow;

            if (!isLocation && now - mLastTapTime < DoubleTapTime && Distance(p, mLastTapPoint) < DoubleTapSlop)
            {
                ToggleZoom(p);
                mLastTapTime = default;
            }
            else
            {
                mLastTapTime = now;
                mLastTapPoint = p;
                MapTapped?.Invoke(mPressSource, p);
            }
            e.Handled = true;
        }

        /// <summary>
        /// Forgets touches that ended without a release reaching this host.
        /// Android cancels some touches (for example the first one after the
        /// app gains focus); Avalonia then only raises PointerCaptureLost,
        /// a direct event on the touched element that never reaches here.
        /// A touch is captured for as long as the finger is down, so an
        /// uncaptured pointer is gone. Left in place it would make a single
        /// finger look like the second finger of a pinch.
        /// </summary>
        void DropStalePointers(IPointer current)
        {
            List<long> stale = null;
            foreach (var kvp in mPointerObjects)
            {
                if (ReferenceEquals(kvp.Value, current) || kvp.Value.Captured != null)
                    continue;
                (stale ??= new List<long>()).Add(kvp.Key);
            }
            if (stale == null)
                return;
            foreach (var id in stale)
            {
                mPointers.Remove(id);
                mPointerObjects.Remove(id);
            }
        }

        void OnWheel(object sender, PointerWheelEventArgs e)
        {
            ZoomAround(e.GetPosition(this), mScale * Math.Pow(1.2, e.Delta.Y));
            e.Handled = true;
        }

        void StartPinch()
        {
            var (a, b) = TwoPointers();
            mPinchStartDistance = Math.Max(1, Distance(a, b));
            mPinchStartScale = mScale;
            mPinchContentPoint = ToContent(Mid(a, b));
        }

        void UpdatePinch()
        {
            var (a, b) = TwoPointers();
            double scale = Math.Clamp(mPinchStartScale * Distance(a, b) / mPinchStartDistance, 1, MaxScale);
            var center = Mid(a, b);
            // Keep the map point that started under the fingers under them.
            mScale = scale;
            mOffset = new Vector(center.X - mPinchContentPoint.X * scale, center.Y - mPinchContentPoint.Y * scale);
            ClampAndApply();
        }

        void ToggleZoom(Point at)
        {
            ZoomAround(at, mScale > 1.01 ? 1 : DoubleTapZoom);
        }

        void ZoomAround(Point at, double scale)
        {
            var content = ToContent(at);
            mScale = Math.Clamp(scale, 1, MaxScale);
            mOffset = new Vector(at.X - content.X * mScale, at.Y - content.Y * mScale);
            ClampAndApply();
        }

        Point ToContent(Point host) => new Point((host.X - mOffset.X) / mScale, (host.Y - mOffset.Y) / mScale);

        void ClampAndApply()
        {
            var size = Bounds.Size;
            double minX = Math.Min(0, size.Width - size.Width * mScale);
            double minY = Math.Min(0, size.Height - size.Height * mScale);
            mOffset = new Vector(Math.Clamp(mOffset.X, minX, 0), Math.Clamp(mOffset.Y, minY, 0));
            ApplyTransform();
        }

        void ApplyTransform()
        {
            if (Child == null)
                return;
            Child.RenderTransformOrigin = RelativePoint.TopLeft;
            Child.RenderTransform = new MatrixTransform(
                Matrix.CreateScale(mScale, mScale) * Matrix.CreateTranslation(mOffset.X, mOffset.Y));
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);
            if (change.Property == ChildProperty)
                ApplyTransform();
        }

        (Point, Point) TwoPointers()
        {
            using var e = mPointers.Values.GetEnumerator();
            e.MoveNext();
            var a = e.Current;
            e.MoveNext();
            return (a, e.Current);
        }

        static Point Mid(Point a, Point b) => new Point((a.X + b.X) / 2, (a.Y + b.Y) / 2);

        static double Distance(Point a, Point b)
        {
            var d = a - b;
            return Math.Sqrt(d.X * d.X + d.Y * d.Y);
        }
    }
}
