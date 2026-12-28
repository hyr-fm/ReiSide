using System;

// A reminder owns one occurrence at a time. A snooze replaces the normal
// interval, even when the configured interval is shorter than the snooze.
internal sealed class WorkReminder
{
    internal const int SnoozeMinutes = 5;
    internal const int CardSeconds = 20;
    // Deferred has never shown its card. A folded Marker has, so another
    // pause must not reopen it. Only completion or snooze starts a new cycle.
    enum Phase { Counting, Snoozed, Deferred, Card, Marker }
    Phase phase;
    double elapsed;

    internal bool Expanded { get { return phase == Phase.Card; } }
    internal bool Pending { get { return phase == Phase.Deferred || Expanded || phase == Phase.Marker; } }
    internal bool NeedsGesture { get; private set; }
    internal bool Hovered;

    void Enter(Phase next)
    {
        phase = next;
        elapsed = 0;
        NeedsGesture = false;
        Hovered = false;
    }

    internal void Tick(double seconds, int minutes, bool defer, bool hidden)
    {
        if (phase == Phase.Marker) return;
        if (Expanded)
        {
            if (defer) Collapse();
            else if (!hidden && !Hovered)
            {
                elapsed += seconds;
                if (elapsed >= CardSeconds) Collapse();
            }
            return;
        }
        if (phase != Phase.Deferred)
        {
            elapsed += seconds;
            int interval = phase == Phase.Snoozed ? SnoozeMinutes : Math.Max(1, minutes);
            if (elapsed < interval * 60.0) return;
            Enter(Phase.Deferred);
        }
        if (defer || hidden) return;
        Enter(Phase.Card);
        NeedsGesture = true;
    }

    internal void GestureStarted() { NeedsGesture = false; }
    internal void Collapse() { if (Expanded) Enter(Phase.Marker); }
    internal void Expand() { if (phase == Phase.Marker) Enter(Phase.Card); }
    internal void Complete() { if (Pending) Reset(); }
    internal void Snooze() { if (Pending) Enter(Phase.Snoozed); }
    internal void Reset() { Enter(Phase.Counting); }
    internal void RestartInterval() { if (phase == Phase.Counting) elapsed = 0; }
}

internal sealed partial class Life
{
    internal readonly WorkReminder RestReminder = new WorkReminder();
    internal readonly WorkReminder WaterReminder = new WorkReminder();
    bool remind = true;
    public bool Remind
    {
        get { return remind; }
        set
        {
            remind = value;
            if (!value) { RestReminder.Reset(); WaterReminder.Reset(); StopReminderGesture(); }
        }
    }

    bool remindWhileWatching;
    internal bool DeferReminders
    {
        get { return Watching && !manualBreak && !remindWhileWatching; }
    }
    bool CanRemind
    {
        get { return Remind && !Suspended && !Napping && !Focusing && !focusDue; }
    }
    internal bool ShowReminders
    {
        get { return CanRemind && (RestReminder.Pending || WaterReminder.Pending); }
    }

    void TickReminders(double dt, bool fullscreen)
    {
        if (!CanRemind) return;
        bool defer = DeferReminders;
        WaterReminder.Tick(dt, WaterMinutes, defer, fullscreen);
        RestReminder.Tick(dt, RestMinutes, defer, fullscreen);
        // Expanded cards already delivered the reminder. Keep the seated pose
        // and never play their gestures a second time when playback ends.
        if (WatchSession) {
            if (WaterReminder.NeedsGesture) WaterReminder.GestureStarted();
            if (RestReminder.NeedsGesture) RestReminder.GestureStarted();
        }
        if (gesture != null && (defer || !gesture.Pending || Generation != reminderGeneration))
            StopReminderGesture();
    }

    void RestartIntervals()
    {
        RestReminder.RestartInterval();
        WaterReminder.RestartInterval();
    }

    // An answer starts the next interval. It says nothing about what the
    // person actually did, so it never goes through Reply, Bond or Record.
    int answersUntilReply;
    double lastAnswer = -WorkReminder.CardSeconds;
    internal void AcceptReminder(WorkReminder item, bool free)
    {
        if (!ShowReminders || !item.Expanded) return;
        item.Complete();
        if (!free || Talk == 0 || Talking || WatchSession || Bubble.Length != 0) return;

        // Two cards answered together count as one exchange. Vary the gap
        // without long random silences or replies on successive occasions.
        if (active - lastAnswer < WorkReminder.CardSeconds) return;
        lastAnswer = active;
        if (answersUntilReply == 0) answersUntilReply = rng.Next(1, 4);
        if (--answersUntilReply > 0) return;
        answersUntilReply = rng.Next(2, 5);
        lastGesture = active;
        Say(item == WaterReminder ? Pick("嗯，慢慢喝", "嗯") : Pick("我也歇一会儿", "嗯，我陪你"));
    }

    WorkReminder gesture;
    int reminderGeneration;
    void StopReminderGesture()
    {
        // A touch or command may already have replaced our gesture.
        if (gesture != null && Generation == reminderGeneration)
        {
            temporary = null;
            actionLeft = 0;
        }
        gesture = null;
    }

    // Both cards appear together. The second gesture waits its turn and
    // is skipped if its reminder has already been handled.
    bool PlayReminderGesture()
    {
        if (temporary == null) gesture = null;
        // The card is already visible. Let an explicit action or a touch
        // finish first. An answered or folded card clears NeedsGesture.
        if (!ActionInProgress && !watchFeedback)
        {
            gesture = WaterReminder.NeedsGesture ? WaterReminder :
                RestReminder.NeedsGesture ? RestReminder : null;
            if (gesture != null)
            {
                gesture.GestureStarted();
                Play(gesture == WaterReminder ? "offer" : "stretch", 7);
                reminderGeneration = Generation;
            }
        }
        return WaterReminder.Expanded || RestReminder.Expanded;
    }
}
