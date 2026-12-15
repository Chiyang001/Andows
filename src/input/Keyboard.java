package top.andows.input;

import android.inputmethodservice.InputMethodService;
import android.view.inputmethod.InputBinding;
import android.view.inputmethod.InputConnection;

// Windows owns composition and the candidate window. Only committed text reaches Android.
public final class Keyboard extends InputMethodService {
    private static Keyboard active;

    @Override public void onCreate() {
        super.onCreate();
        active = this;
    }

    @Override public void onDestroy() {
        if (active == this) active = null;
        super.onDestroy();
    }

    @Override public boolean onEvaluateFullscreenMode() { return false; }
    @Override public boolean onEvaluateInputViewShown() { return false; }

    // Called on the IME main thread. Never redirect text from another virtual display.
    static boolean commit(int displayId, String text, String client, int user) {
        Keyboard ime = active;
        if (ime == null || !ime.getCurrentInputStarted() || ime.getCurrentInputEditorInfo() == null) return false;
        if (client != null) {
            InputBinding binding = ime.getCurrentInputBinding();
            if (binding == null || user != binding.getUid() / 100000 ||
                    !client.equals(ime.getCurrentInputEditorInfo().packageName)) return false;
        } else if (ime.getWindow().getWindow().getWindowManager().getDefaultDisplay().getDisplayId() != displayId) {
            return false;
        }
        InputConnection connection = ime.getCurrentInputConnection();
        return connection != null && connection.commitText(text, 1);
    }
}
