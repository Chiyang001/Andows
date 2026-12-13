package top.andows.test;
import android.app.Activity;
import android.opengl.GLES30;
import android.opengl.GLSurfaceView;
import android.os.Bundle;
import android.util.Log;
import javax.microedition.khronos.opengles.GL10;
import javax.microedition.khronos.egl.EGLConfig;

// Real GLES context, draw loop and input, using a large uncompressed test asset.
public class GameProbe extends Activity implements GLSurfaceView.Renderer {
    private volatile boolean touched;
    private int frames;
    private int width,height;
    public void onCreate(Bundle state) {
        super.onCreate(state);
        GLSurfaceView view=new GLSurfaceView(this);
        view.setEGLContextClientVersion(3);
        view.setRenderer(this);
        view.setOnTouchListener((v,event)->{ touched=true;return true; });
        setContentView(view);
    }
    public void onSurfaceCreated(GL10 gl,EGLConfig cfg){
        Log.i("AndowsGameTest","GL="+GLES30.glGetString(GLES30.GL_VERSION));
    }
    public void onSurfaceChanged(GL10 gl,int w,int h){
        width=w; height=h;
        Log.i("AndowsGameTest","size="+w+"x"+h);
    }
    public void onDrawFrame(GL10 gl){
        GLES30.glDisable(GLES30.GL_SCISSOR_TEST);
        GLES30.glClearColor(.06f,.18f,.17f,1f);
        GLES30.glClear(GLES30.GL_COLOR_BUFFER_BIT);
        GLES30.glEnable(GLES30.GL_SCISSOR_TEST);
        GLES30.glScissor((int)((width-120)*(.5+.46*Math.sin(frames*.04))),height/2-60,120,120);
        GLES30.glClearColor(touched?1f:.12f,.85f,.5f,1f);
        GLES30.glClear(GLES30.GL_COLOR_BUFFER_BIT);
        if(++frames%60==0)Log.i("AndowsGameTest","frames="+frames+" input="+touched+" error="+GLES30.glGetError());
    }
}
