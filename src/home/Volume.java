package top.andows.home;

import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.media.AudioManager;

// Only the system/shell can invoke this explicit receiver. Let SystemUI render
// and handle the slider even when the launcher is in the background.
public final class Volume extends BroadcastReceiver {
    @Override public void onReceive(Context context, Intent intent) {
        AudioManager audio=context.getSystemService(AudioManager.class);
        final int stream=AudioManager.STREAM_MUSIC;
        int limit=audio.getStreamMaxVolume(stream);
        int now=audio.getStreamVolume(stream);
        int next;
        if(intent.getBooleanExtra("mute",false)){
            android.content.SharedPreferences prefs=context.getSharedPreferences("volume",Context.MODE_PRIVATE);
            if(now>0){
                prefs.edit().putInt("previous",now).apply();
                next=0;
            }else next=Math.min(limit,prefs.getInt("previous",Math.max(1,limit/2)));
        }else{
            int steps=intent.getIntExtra("steps",0);
            if(steps==0 || steps>20 || steps< -20)return;
            next=Math.max(0,Math.min(limit,now+steps*Math.max(1,Math.round(limit*.05f))));
        }
        audio.setStreamVolume(stream,next,AudioManager.FLAG_SHOW_UI);
        setResultCode(audio.getStreamVolume(stream)==next?1:0);
    }
}
