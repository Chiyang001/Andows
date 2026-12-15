package com.genymobile.scrcpy.video;

import android.os.Handler;
import android.os.SystemClock;
import java.io.File;

// One virtual display per app_process. Only the GL thread changes the pending frame.
// SurfaceTexture.updateTexImage() latches the latest buffer, so we can coalesce callbacks
// without ever dropping a reference frame from an already encoded H.264 stream.
public final class LatestFrame {
    private static volatile LatestFrame current;
    private static volatile File pace;
    private static volatile long interactiveUntil;
    private final Handler handler;
    private final Runnable draw;
    private int queued;
    private boolean pending, scheduled;
    private long last, checkAfter;
    private int interval;
    private final Runnable wake = () -> { scheduled = false; pump(); };

    // The guard sets a per-display hint only on a change of window state.
    // User input resumes full speed immediately, even between guard samples.
    public static void bind(int display) {
        pace = new File("/data/local/tmp/andows-pace-" + display);
        pace.delete();
    }

    public static void unbind() {
        if (pace != null) pace.delete();
    }

    public static void interactive() {
        interactiveUntil = SystemClock.uptimeMillis() + 3000;
    }

    public LatestFrame(Handler handler, Runnable draw) {
        this.handler = handler;
        this.draw = draw;
        current = this;
    }

    public void available() {
        pending = true;
        pump();
    }

    public static void encoded() {
        LatestFrame self = current;
        if (self != null) self.handler.post(self::complete);
    }

    private void complete() {
        if (queued > 0) --queued;
        pump();
    }

    private void pump() {
        if (current != this || !pending) return;
        long now = SystemClock.uptimeMillis();
        long elapsed = now - last;
        if (now >= checkAfter) {
            checkAfter = now + 200;
            long mode = pace == null ? 0 : pace.length();
            // A visible video still needs every frame when another app gets focus.
            interval = mode == 2 ? 250 : 0;
        }
        long delay = queued >= 2 ? 160 : 0;
        if (now > interactiveUntil) delay = Math.max(delay, interval);
        if (elapsed < delay) {
            if (!scheduled) {
                scheduled = true;
                handler.postDelayed(wake, delay - elapsed);
            }
            return;
        }
        if (scheduled) {
            handler.removeCallbacks(wake);
            scheduled = false;
        }
        // If a codec drops its input during startup or reset it need not return a buffer.
        if (elapsed >= 160) queued = 0;
        ++queued;
        pending = false;
        last = now;
        draw.run();
    }

    public void release() {
        if (current == this) current = null;
        handler.removeCallbacks(wake);
    }
}
