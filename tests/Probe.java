package top.andows.test;
import android.app.Activity;
import android.os.Bundle;
import android.widget.*;
import android.view.Gravity;
public class Probe extends Activity {
    @Override public void onCreate(Bundle b) {
        super.onCreate(b);
        LinearLayout root = new LinearLayout(this);
        root.setOrientation(LinearLayout.VERTICAL);
        root.setGravity(Gravity.CENTER);
        root.setBackgroundColor(0xfff3f8f6);
        TextView title = new TextView(this);
        title.setText("你好，Andows");
        title.setTextColor(0xff16362d);
        title.setTextSize(30);
        root.addView(title);
        TextView lang = new TextView(this);
        lang.setText("当前语言  "+getResources().getConfiguration().getLocales().toLanguageTags());
        lang.setTextSize(16);
        lang.setPadding(0,20,0,48);
        root.addView(lang);
        Button count = new Button(this);
        count.setText("点我测试");
        count.setOnClickListener(v -> count.setText("已点击 "+(++i)+" 次"));
        root.addView(count);
        if (getIntent().getBooleanExtra("ime_test", false)) {
            EditText input = new EditText(this);
            input.setHint("输入中文测试");
            input.setSingleLine(true);
            root.addView(input, new LinearLayout.LayoutParams(-1, -2));
            input.requestFocus();
        }
        setContentView(root);
    }
    int i = 0;
}
