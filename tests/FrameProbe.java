package top.andows.test;

import android.app.Activity;
import android.content.Context;
import android.graphics.*;
import android.os.Bundle;
import android.view.MotionEvent;
import android.view.View;

// Deterministic list motion, with a center marker that changes on each drag direction.
public final class FrameProbe extends Activity {
    @Override public void onCreate(Bundle state){
        super.onCreate(state);
        setContentView(new Feed(this));
    }
    static class Feed extends View {
        final Paint ink=new Paint(Paint.ANTI_ALIAS_FLAG);
        final Bitmap tile=Bitmap.createBitmap(320,186,Bitmap.Config.ARGB_8888);
        boolean bright;
        int frame;
        Feed(Context c){
            super(c);
            Canvas img=new Canvas(tile);
            java.util.Random random=new java.util.Random(108);
            for(int j=0;j<650;j++){
                ink.setColor(0xff000000|random.nextInt(0xffffff));
                img.drawCircle(random.nextInt(320),random.nextInt(186),random.nextInt(36)+2,ink);
            }
        }
        @Override public boolean onTouchEvent(MotionEvent event){
            if(event.getActionMasked()==MotionEvent.ACTION_DOWN || event.getActionMasked()==MotionEvent.ACTION_MOVE){
                bright=event.getY()<getHeight()/2;
                invalidate();
            }
            return true;
        }
        @Override public void onDraw(Canvas c){
            float scale=getWidth()/800f;
            c.drawColor(0xfff5f8f7);
            c.scale(scale,scale);
            ink.setTextSize(27);
            int pos=(frame++*13)%413;
            for(int y=-pos;y<getHeight()/scale;y+=413){
                ink.setColor(0xff112f27);
                c.drawBitmap(tile,null,new Rect(26,y+14,774,y+326),ink);
                c.drawText("Andows     列表滚动测试     0123456789",32,y+370,ink);
            }
            ink.setColor(bright?Color.WHITE:Color.BLACK);
            float mid=getHeight()/scale/2;
            c.drawRect(300,mid-100,500,mid+100,ink);
            postInvalidateOnAnimation();
        }
    }
}
