using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using System;

namespace EmoTracker.Mobile
{
    /// <summary>
    /// Press and hold as the touch stand-in for a right click. Shared desktop
    /// controls opt in under <c>#if ANDROID</c>:
    ///
    ///   TrackableItemControl - hold = right click (regress / clear an item)
    ///   ChestListControl     - tap = left click, hold = right click
    ///
    /// A hold fires after <see cref="HoldTime"/> if the finger stays within
    /// <see cref="Slop"/>; the device buzzes, and the control takes pointer
    /// capture so the release does not also count as a tap or button click.
    /// Mouse input is untouched, so a mouse right click still works.
    /// </summary>
    public sealed class TouchHold
    {
        public static readonly TimeSpan HoldTime = TimeSpan.FromMilliseconds(450);
        const double Slop = 12;

        readonly Control mControl;
        readonly Action mOnHold;
        readonly Action mOnTap;
        readonly DispatcherTimer mTimer;

        IPointer mPointer;
        Point mStart;
        bool mFired;
        bool mMoved;

        TouchHold(Control control, Action onHold, Action onTap)
        {
            mControl = control;
            mOnHold = onHold;
            mOnTap = onTap;
            mTimer = new DispatcherTimer { Interval = HoldTime };
            mTimer.Tick += OnTimer;

            control.AddHandler(InputElement.PointerPressedEvent, OnPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
            control.AddHandler(InputElement.PointerMovedEvent, OnMoved, RoutingStrategies.Tunnel, handledEventsToo: true);
            control.AddHandler(InputElement.PointerReleasedEvent, OnReleased, RoutingStrategies.Tunnel, handledEventsToo: true);
            control.PointerCaptureLost += (_, e) =>
            {
                if (ReferenceEquals(e.Pointer, mPointer) && !mFired)
                    Cancel();
            };
        }

        /// <summary>
        /// Calls <paramref name="onHold"/> on press and hold. With
        /// <paramref name="onTap"/>, a short touch calls it on release (the
        /// control must then ignore touch presses itself).
        /// </summary>
        public static void Attach(Control control, Action onHold, Action onTap = null)
        {
            _ = new TouchHold(control, onHold, onTap);
        }

        void OnPressed(object sender, PointerPressedEventArgs e)
        {
            if (e.Pointer.Type != PointerType.Touch && e.Pointer.Type != PointerType.Pen)
                return;
            // Avalonia on Android can deliver the same touch press twice.
            if (ReferenceEquals(e.Pointer, mPointer))
                return;
            if (mPointer != null)
            {
                // Second finger: not a hold.
                Cancel();
                return;
            }

            mPointer = e.Pointer;
            mStart = e.GetPosition(mControl);
            mFired = false;
            mMoved = false;
            mTimer.Start();
        }

        void OnMoved(object sender, PointerEventArgs e)
        {
            if (!ReferenceEquals(e.Pointer, mPointer))
                return;

            var d = e.GetPosition(mControl) - mStart;
            if (!mFired && Math.Sqrt(d.X * d.X + d.Y * d.Y) > Slop)
            {
                // A drag (scrolling, panning), not a hold or tap.
                mMoved = true;
                mTimer.Stop();
            }
        }

        void OnReleased(object sender, PointerReleasedEventArgs e)
        {
            if (!ReferenceEquals(e.Pointer, mPointer))
                return;

            bool fired = mFired;
            bool moved = mMoved;
            mTimer.Stop();
            mPointer = null;

            if (fired)
            {
                if (ReferenceEquals(e.Pointer.Captured, mControl))
                    e.Pointer.Capture(null);
                e.Handled = true;
            }
            else if (!moved && mOnTap != null)
            {
                mOnTap();
                e.Handled = true;
            }
        }

        void OnTimer(object sender, EventArgs e)
        {
            mTimer.Stop();
            if (mPointer == null || mMoved)
                return;

            mFired = true;
            // Take the touch away from inner buttons so its release is not a click.
            mPointer.Capture(mControl);
            MobileFeedback.LongPress();
            mOnHold();
        }

        void Cancel()
        {
            mTimer.Stop();
            mPointer = null;
            mMoved = true;
        }
    }
}
