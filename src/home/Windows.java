package top.andows.home;

import android.content.ContentProvider;
import android.content.ContentValues;
import android.database.Cursor;
import android.net.Uri;
import android.os.Binder;
import android.os.ParcelFileDescriptor;
import java.io.FileNotFoundException;
import java.io.IOException;
import java.io.OutputStream;
import java.nio.charset.StandardCharsets;

// One read-only stream for the Windows desktop window, no polling or port.
public final class Windows extends ContentProvider {
    private static OutputStream stream;
    @Override public ParcelFileDescriptor openFile(Uri uri, String mode) throws FileNotFoundException {
        if (Binder.getCallingUid()!=2000 || !"r".equals(mode)) throw new SecurityException();
        synchronized (Windows.class) {
            try {
                if (stream!=null) stream.close();
                ParcelFileDescriptor[] pipe=ParcelFileDescriptor.createPipe();
                stream=new ParcelFileDescriptor.AutoCloseOutputStream(pipe[1]);
                return pipe[0];
            } catch (IOException e) { throw new FileNotFoundException(); }
        }
    }
    static synchronized boolean launch(String id) {
        if (stream==null) return false;
        try {
            stream.write((id+"\n").getBytes(StandardCharsets.UTF_8));
            stream.flush();
            return true;
        } catch (IOException e) {
            try { stream.close(); } catch (IOException ignored) {}
            stream=null;
            return false;
        }
    }
    @Override public boolean onCreate(){return true;}
    @Override public String getType(Uri uri){return null;}
    @Override public Cursor query(Uri uri,String[] p,String s,String[] a,String order){return null;}
    @Override public Uri insert(Uri uri,ContentValues values){return null;}
    @Override public int update(Uri uri,ContentValues values,String s,String[] a){return 0;}
    @Override public int delete(Uri uri,String s,String[] a){return 0;}
}
