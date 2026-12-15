package com.genymobile.scrcpy.wrappers;

import android.content.IContentProvider;
import android.content.ComponentName;
import android.os.Binder;
import android.os.Bundle;
import android.view.KeyEvent;

public final class AndowsInput {
    private static final String AUTHORITY = "top.andows.input.text";
    private boolean pasted;

    // Android places the IME window on display 0 for public displays. Pass
    // the focused task, never editor content, to verify the actual client.
    private static boolean focusedClient(int display, Bundle extras) throws ReflectiveOperationException {
        Object service = Class.forName("android.app.ActivityTaskManager").getMethod("getService").invoke(null);
        Object task = Class.forName("android.app.IActivityTaskManager").getMethod("getFocusedRootTaskInfo").invoke(service);
        if (task == null || task.getClass().getField("displayId").getInt(task) != display) return false;
        ComponentName top = (ComponentName) task.getClass().getField("topActivity").get(task);
        if (top == null) return false;
        extras.putString("package", top.getPackageName());
        extras.putInt("user", task.getClass().getField("userId").getInt(task));
        return true;
    }

    // Do not send editor text when the user selected another Android keyboard.
    public boolean commit(int display, String text) {
        if (display < 0 || text == null || text.isEmpty()) return false;
        ActivityManager manager = ServiceManager.getActivityManager();
        try {
            try (ContentProvider settings = manager.createSettingsProvider()) {
                if (settings == null || !"top.andows.input/.Keyboard".equals(
                        settings.getValue(ContentProvider.TABLE_SECURE, "default_input_method"))) return false;
            }
            Bundle extras = new Bundle();
            if (android.os.Build.VERSION.SDK_INT >= 33 && android.content.pm.PackageManager.PERMISSION_GRANTED
                    != com.genymobile.scrcpy.FakeContext.get().checkCallingOrSelfPermission("android.permission.ADD_TRUSTED_DISPLAY")
                    && !focusedClient(display, extras)) return false;
            int user = extras.getInt("user", 0);
            Binder token = new Binder();
            IContentProvider target = manager.getContentProviderExternal(AUTHORITY, token, user);
            if (target == null) return false;
            ContentProvider input = new ContentProvider(manager, target, AUTHORITY, token);
            try {
                extras.putString("text", text);
                extras.putInt("display", display);
                Bundle reply = input.call("commit", null, extras);
                return reply != null && reply.getBoolean("committed");
            } finally {
                if (user == 0) input.close();
                else try { manager.releaseProfileProvider(AUTHORITY, token, user); }
                     catch (ReflectiveOperationException ignored) { /* Never retry a delivered commit. */ }
            }
        } catch (Exception ignored) {
            return false;
        }
    }

    // The SDK client sends SET_CLIPBOARD before Ctrl+V. Consume its paired key
    // after a successful direct commit or it would paste stale Android data too.
    public boolean paste(int display, String text, boolean pasteKey) {
        boolean ok = commit(display, text);
        pasted = ok && !pasteKey;
        return ok;
    }

    public boolean consumeKey(int action, int key, int meta) {
        if (!pasted) return false;
        boolean ctrlV = key == KeyEvent.KEYCODE_V && (meta & KeyEvent.META_CTRL_ON) != 0;
        if (!ctrlV || action == KeyEvent.ACTION_UP) pasted = false;
        return ctrlV;
    }
}
