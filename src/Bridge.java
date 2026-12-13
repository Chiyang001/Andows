package top.andows;

import android.content.Context;
import android.content.pm.*;
import android.content.res.Configuration;
import android.graphics.*;
import android.graphics.drawable.Drawable;
import android.os.LocaleList;
import android.util.Base64;
import java.io.ByteArrayOutputStream;
import java.util.Locale;

// Runs as the adb shell inside the dedicated virtual device.
public final class Bridge {
    public static void main(String[] args) throws Exception {
        android.os.Looper.prepareMainLooper();
        Class<?> thread = Class.forName("android.app.ActivityThread");
        Object t = thread.getMethod("systemMain").invoke(null);
        Context context = (Context) thread.getMethod("getSystemContext").invoke(t);
        if ("session".equals(args[0])) {
            Context shell = context.createPackageContext("com.android.shell", 0);
            PackageInstaller installer = shell.getPackageManager().getPackageInstaller();
            PackageInstaller.SessionParams params = new PackageInstaller.SessionParams(
                PackageInstaller.SessionParams.MODE_FULL_INSTALL);
            params.setInstallScenario(PackageManager.INSTALL_SCENARIO_FAST);
            params.setSize(Long.parseLong(args[1]));
            params.setAppPackageName(args[2]);
            System.out.println("SESSION="+installer.createSession(params));
        } else if ("locale".equals(args[0])) {
            Class<?> api = Class.forName("android.app.IActivityManager");
            Object am = Class.forName("android.app.ActivityManager").getMethod("getService").invoke(null);
            Configuration c = (Configuration) api.getMethod("getConfiguration").invoke(am);
            if (!Locale.SIMPLIFIED_CHINESE.equals(c.getLocales().get(0))) {
                c.setLocales(new LocaleList(Locale.SIMPLIFIED_CHINESE));
                Configuration.class.getField("userSetLocale").setBoolean(c, true);
                api.getMethod("updatePersistentConfiguration",Configuration.class).invoke(am,c);
            }
            c = (Configuration) api.getMethod("getConfiguration").invoke(am);
            System.out.println("LOCALE="+c.getLocales().toLanguageTags());
        } else {
            Configuration c = new Configuration(context.getResources().getConfiguration());
            c.setLocale(Locale.SIMPLIFIED_CHINESE);
            PackageManager pm = context.createConfigurationContext(c).getPackageManager();
            ApplicationInfo app = pm.getApplicationInfo(args[0], 0);
            android.content.Intent launch = pm.getLaunchIntentForPackage(args[0]);
            if(launch!=null && launch.getComponent()!=null){
                ActivityInfo info=pm.getActivityInfo(launch.getComponent(),0);
                System.out.println("ORIENTATION="+info.screenOrientation);
                System.out.println("LAUNCHER="+launch.getComponent().flattenToShortString());
            }
            System.out.println("GAME="+(app.category==ApplicationInfo.CATEGORY_GAME ||
                (app.flags & ApplicationInfo.FLAG_IS_GAME)!=0));
            System.out.println("NAME="+encode(pm.getApplicationLabel(app).toString().getBytes("UTF-8")));
            Drawable icon = pm.getApplicationIcon(app);
            Bitmap b = Bitmap.createBitmap(128,128,Bitmap.Config.ARGB_8888);
            icon.setBounds(0,0,128,128);
            icon.draw(new Canvas(b));
            ByteArrayOutputStream stream = new ByteArrayOutputStream();
            b.compress(Bitmap.CompressFormat.PNG,100,stream);
            System.out.println("ICON="+encode(stream.toByteArray()));
        }
        System.exit(0);
    }
    static String encode(byte[] b) {return Base64.encodeToString(b, Base64.NO_WRAP);}
}
