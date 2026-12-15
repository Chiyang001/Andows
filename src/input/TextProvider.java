package top.andows.input;

import android.content.ContentProvider;
import android.content.ContentValues;
import android.database.Cursor;
import android.net.Uri;
import android.os.Binder;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import java.util.concurrent.FutureTask;
import java.util.concurrent.TimeUnit;

// Synchronous Binder call keeps commits ordered with the following Enter/Backspace.
// No editable text in broadcasts, logs, command lines or the global clipboard.
public final class TextProvider extends ContentProvider {
    private final Handler main = new Handler(Looper.getMainLooper());

    @Override public Bundle call(String method, String arg, Bundle extras) {
        int uid = Binder.getCallingUid();
        if (uid != 2000 && uid != 0) throw new SecurityException();
        if (!"commit".equals(method) || extras == null) return null;
        String text = extras.getString("text");
        int display = extras.getInt("display", -1);
        if (display < 0 || text == null || text.isEmpty() || text.length() > 131072) return null;
        String client = extras.getString("package");
        int user = extras.getInt("user", -1);
        FutureTask<Boolean> task = new FutureTask<>(() -> Keyboard.commit(display, text, client, user));
        if (!main.post(task)) return null;
        try {
            Bundle reply = new Bundle();
            reply.putBoolean("committed", task.get(500, TimeUnit.MILLISECONDS));
            return reply;
        } catch (Exception e) {
            task.cancel(false);
            return null;
        }
    }

    @Override public boolean onCreate() { return true; }
    @Override public String getType(Uri uri) { return null; }
    @Override public Cursor query(Uri uri, String[] p, String s, String[] a, String order) { return null; }
    @Override public Uri insert(Uri uri, ContentValues values) { return null; }
    @Override public int update(Uri uri, ContentValues values, String s, String[] a) { return 0; }
    @Override public int delete(Uri uri, String s, String[] a) { return 0; }
}
