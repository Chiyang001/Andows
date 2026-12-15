package top.andows.test;

import android.app.Activity;
import android.os.Bundle;
import android.os.Handler;
import android.net.Uri;
import android.util.Log;
import android.widget.VideoView;
import android.widget.FrameLayout;
import android.view.Gravity;

// Feed-style portrait playback: a moving video surface and a static area below it.
public final class VideoProbe extends Activity {
    @Override public void onCreate(Bundle state) {
        super.onCreate(state);
        if (getIntent().getBooleanExtra("wide", false)) {
            setRequestedOrientation(android.content.pm.ActivityInfo.SCREEN_ORIENTATION_LANDSCAPE);
        }
        FrameLayout page = new FrameLayout(this);
        VideoView video = new VideoView(this);
        page.addView(video, new FrameLayout.LayoutParams(-1, -2, Gravity.TOP));
        setContentView(page);
        video.setOnPreparedListener(player -> {
            player.setLooping(true);
            Handler handler = new Handler(getMainLooper());
            handler.postDelayed(new Runnable() {
                public void run() {
                    if (isDestroyed() || isFinishing() || !video.isPlaying()) return;
                    android.os.PersistableBundle data = player.getMetrics();
                    Log.i("AndowsVideo", "ms=" + video.getCurrentPosition() + " frames=" +
                        data.getLong("android.media.mediaplayer.frames", -1) + " drops=" +
                        data.getLong("android.media.mediaplayer.dropped", -1));
                    handler.postDelayed(this, 2000);
                }
            }, 1500);
        });
        video.setVideoURI(Uri.parse("android.resource://" + getPackageName() + "/raw/clip"));
        video.start();
    }
}
