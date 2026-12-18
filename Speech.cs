using System;
using System.Windows.Forms;
using System.Windows.Forms.Automation;

/// <summary>
/// Speaks short messages through the screen reader with UI Automation notifications.
/// NVDA, JAWS and Narrator read them wherever the focus is, so the user does not have to look for them.
/// </summary>
internal static class Speech
{
    /// <summary>Set from the user's "automatic status announcements" preference.</summary>
    public static bool Enabled = true;

    /// <param name="interrupt">Replace speech that is still queued from this app, for urgent or superseding messages.</param>
    /// <returns>True when the notification was raised.</returns>
    public static bool Announce(Control source, string text, bool interrupt = false)
    {
        if (!Enabled || source == null || source.IsDisposed || string.IsNullOrWhiteSpace(text)) return false;
        try
        {
            if (!source.IsHandleCreated) return false;
            return source.AccessibilityObject.RaiseAutomationNotification(AutomationNotificationKind.Other,
                interrupt ? AutomationNotificationProcessing.ImportantMostRecent : AutomationNotificationProcessing.All, text.Trim());
        }
        // Notifications need Windows 10 1709 or later; older systems simply stay silent.
        catch (Exception) { return false; }
    }
}
