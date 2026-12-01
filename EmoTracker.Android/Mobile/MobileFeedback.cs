using Android.App;
using Android.Views;

namespace EmoTracker.Mobile
{
    /// <summary>Haptic feedback for touch actions.</summary>
    public static class MobileFeedback
    {
        /// <summary>Set by MainActivity once its window exists.</summary>
        public static Activity Activity { get; set; }

        /// <summary>The system long-press buzz (respects the user's haptics setting).</summary>
        public static void LongPress()
        {
            try
            {
                Activity?.Window?.DecorView?.PerformHapticFeedback(FeedbackConstants.LongPress);
            }
            catch
            {
                // Haptics are a nicety; never let them break input.
            }
        }
    }
}
