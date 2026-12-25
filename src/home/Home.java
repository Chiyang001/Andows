package top.andows.home;

import android.app.Activity;
import android.content.*;
import android.content.pm.*;
import android.graphics.*;
import android.graphics.drawable.*;
import android.os.Bundle;
import android.text.*;
import android.view.*;
import android.view.inputmethod.InputMethodManager;
import android.widget.*;
import java.util.*;

public final class Home extends Activity {
    // Android can resume HOME before first-boot provisioning has finished.
    // Exclude bundled extras even if an update exposes a new launcher activity.
    private static final List<String> FACTORY_EXTRAS=Arrays.asList(
        "com.mumu.store","com.netease.mumu.cloner","com.mumu.acc","com.mumu.shared.sdk",
        "com.nemu.oaidmanager","com.nemu.nlp");
    private static final int INK=0xff143b34, SOFT=0xff41685d, GREEN=0xff00694e;
    private static final int WRAP=-2, FULL=-1;
    private final Map<String,ResolveInfo> apps=new LinkedHashMap<>();
    private final List<String> recent=new ArrayList<>();
    private EditText search;
    private TextView title,all;
    private GridLayout grid;
    private ScrollView scroll;
    private boolean overview;
    private int dp(float n){return Math.round(getResources().getDisplayMetrics().density*n);}
    private GradientDrawable rounded(int color,float radius){
        GradientDrawable shape=new GradientDrawable();
        shape.setColor(color);shape.setCornerRadius(dp(radius));return shape;
    }
    private LinearLayout line(boolean vertical){
        LinearLayout layout=new LinearLayout(this);
        layout.setOrientation(vertical?LinearLayout.VERTICAL:LinearLayout.HORIZONTAL);
        layout.setGravity(Gravity.CENTER_VERTICAL);
        return layout;
    }
    private TextView label(String text,int size,int color,boolean bold){
        TextView view=new TextView(this);
        view.setText(text);view.setTextColor(color);view.setTextSize(size);
        view.setTypeface(Typeface.create("sans-serif-medium",bold?Typeface.BOLD:Typeface.NORMAL));
        view.setSingleLine();view.setEllipsize(TextUtils.TruncateAt.END);
        return view;
    }
    private void gap(LinearLayout layout,int height){layout.addView(new Space(this),1,dp(height));}
    private final class Wallpaper extends View {
        private final Paint ink=new Paint(Paint.ANTI_ALIAS_FLAG);
        Wallpaper(){super(Home.this);}
        protected void onDraw(Canvas canvas){
            float w=getWidth(),h=getHeight();
            ink.setShader(new LinearGradient(0,0,w,h,new int[]{0xfff7faf6,0xffe5f6ef,0xffcae8dd},null,Shader.TileMode.CLAMP));
            canvas.drawPaint(ink);ink.setShader(null);
            ink.setColor(0x2021aa8b);
            canvas.drawCircle(w*.94f,h*1.47f,h*.79f,ink);
            ink.setColor(0x18ffffff);
            canvas.drawCircle(w*.12f,h*1.4f,h*.77f,ink);
            ink.setColor(0x144faf76);canvas.drawCircle(w*.88f,-h*.37f,h*.59f,ink);
        }
    }
    @Override public void onCreate(Bundle state){
        super.onCreate(state);
        getWindow().setStatusBarColor(0xffedf8f1);
        getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR);
        FrameLayout root=new FrameLayout(this);
        root.addView(new Wallpaper());
        LinearLayout body=line(true);
        body.setFocusableInTouchMode(true);
        int pad=dp(getResources().getConfiguration().screenWidthDp>=640?36:20);
        body.setPadding(pad,dp(20),pad,dp(14));
        root.addView(body,new FrameLayout.LayoutParams(FULL,FULL));
        LinearLayout header=line(false);
        ImageView logo=new ImageView(this);logo.setImageDrawable(getApplicationInfo().loadIcon(getPackageManager()));
        header.addView(logo,dp(32),dp(32));
        TextView brand=label("Andows",23,INK,true);brand.setPadding(dp(10),0,0,0);
        header.addView(brand,new LinearLayout.LayoutParams(0,WRAP,1));
        TextClock date=new TextClock(this);
        date.setFormat12Hour("M月d日  EEEE");date.setFormat24Hour("M月d日  EEEE");
        date.setTextColor(SOFT);date.setTextSize(14);
        header.addView(date);body.addView(header,FULL,WRAP);
        gap(body,20);
        search=new EditText(this);
        search.setHint("搜索应用");search.setHintTextColor(SOFT);
        search.setTextSize(15);search.setTextColor(INK);search.setSingleLine();
        search.setBackground(rounded(0xdfffffff,26));search.setPadding(dp(18),0,dp(18),0);
        search.setCompoundDrawablesWithIntrinsicBounds(android.R.drawable.ic_menu_search,0,0,0);
        search.setCompoundDrawableTintList(android.content.res.ColorStateList.valueOf(SOFT));
        search.setCompoundDrawablePadding(dp(10));
        search.addTextChangedListener(new TextWatcher(){
            public void beforeTextChanged(CharSequence s,int start,int count,int after){}
            public void onTextChanged(CharSequence s,int start,int before,int count){}
            public void afterTextChanged(Editable e){render();}
        });
        body.addView(search,FULL,dp(48));
        gap(body,14);
        LinearLayout section=line(false);
        title=label("",15,GREEN,true);
        section.addView(title,new LinearLayout.LayoutParams(0,WRAP,1));
        all=label("所有应用",14,GREEN,false);
        all.setGravity(Gravity.CENTER);all.setBackground(rounded(0xbaffffff,20));
        all.setOnClickListener(v->show(false));
        section.addView(all,dp(94),dp(36));
        body.addView(section,FULL,dp(40));
        scroll=new ScrollView(this);grid=new GridLayout(this);
        scroll.addView(grid,new ScrollView.LayoutParams(FULL,WRAP));
        body.addView(scroll,new LinearLayout.LayoutParams(FULL,0,1));
        setContentView(root);body.requestFocus();
        readIntent(getIntent());
    }
    private void open(Intent intent){
        try{startActivity(intent.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK));}
        catch(RuntimeException e){Toast.makeText(this,"应用暂时无法打开",Toast.LENGTH_SHORT).show();}
    }
    private void show(boolean selected){
        overview=selected;search.setText("");search.clearFocus();
        getSystemService(InputMethodManager.class).hideSoftInputFromWindow(search.getWindowToken(),0);
        render();
    }
    private void readIntent(Intent intent){
        String tasks=intent.getStringExtra("tasks");
        if(tasks!=null){
            recent.clear();
            for(String id:tasks.split(","))if(!recent.contains(id))recent.add(id);
        }
        show(intent.getBooleanExtra("overview",false));
    }
    @Override protected void onNewIntent(Intent intent){super.onNewIntent(intent);setIntent(intent);readIntent(intent);}
    @Override protected void onResume(){
        super.onResume();
        PackageManager pm=getPackageManager();
        Intent query=new Intent(Intent.ACTION_MAIN).addCategory(Intent.CATEGORY_LAUNCHER);
        List<ResolveInfo> targets=pm.queryIntentActivities(query,0);
        Collections.sort(targets,new ResolveInfo.DisplayNameComparator(pm));
        apps.clear();
        for(ResolveInfo info:targets){
            String id=info.activityInfo.packageName;
            if(FACTORY_EXTRAS.contains(id))continue;
            if((info.activityInfo.applicationInfo.flags&ApplicationInfo.FLAG_SYSTEM)!=0 &&
                !Arrays.asList("com.android.settings","com.android.documentsui","com.android.gallery3d","com.android.vending","com.android.deskclock").contains(id))continue;
            if(info.activityInfo.exported && !apps.containsKey(id))apps.put(id,info);
        }
        render();
    }
    @Override public void onBackPressed(){show(false);}
    private void render(){
        if(grid==null)return;
        grid.removeAllViews();scroll.scrollTo(0,0);
        String term=search.getText().toString().trim().toLowerCase(Locale.ROOT);
        title.setText(overview?"最近任务":"所有应用");
        all.setVisibility(overview?View.VISIBLE:View.GONE);
        int width=getResources().getConfiguration().screenWidthDp;
        int count=Math.min(8,Math.max(2,(width-(width>=640?72:40))/90));
        grid.setColumnCount(count);
        PackageManager pm=getPackageManager();
        int i=0;
        for(String id:overview?recent:apps.keySet()){
            ResolveInfo info=apps.get(id);
            if(info==null)continue;
            String name=info.loadLabel(pm).toString();
            if(!name.toLowerCase(Locale.ROOT).contains(term) && !id.toLowerCase(Locale.ROOT).contains(term))continue;
            LinearLayout cell=line(true);cell.setGravity(Gravity.CENTER);
            ImageView icon=new ImageView(this);icon.setImageDrawable(info.loadIcon(pm));
            int iconSize=dp(width>=640?64:54);
            cell.addView(icon,iconSize,iconSize);gap(cell,7);
            TextView text=label(name,width>=640?15:13,INK,false);text.setGravity(Gravity.CENTER);
            cell.addView(text,FULL,WRAP);
            cell.setPadding(dp(4),0,dp(4),0);
            cell.setBackground(new RippleDrawable(android.content.res.ColorStateList.valueOf(0x24046f57),null,rounded(Color.WHITE,18)));
            cell.setOnClickListener(v->{
                recent.remove(id);recent.add(0,id);
                if((info.activityInfo.applicationInfo.flags & ApplicationInfo.FLAG_SYSTEM)!=0){
                    open(Intent.makeMainActivity(new ComponentName(id,info.activityInfo.name)));
                }else if(!Windows.launch(id)){
                    Toast.makeText(this,"正在连接 Andows 窗口，请稍后重试",Toast.LENGTH_SHORT).show();
                }
            });
            GridLayout.LayoutParams params=new GridLayout.LayoutParams(GridLayout.spec(i/count),GridLayout.spec(i%count));
            params.width=(getResources().getDisplayMetrics().widthPixels-2*dp(width>=640?36:20))/count;
            params.height=dp(width>=640?118:106);grid.addView(cell,params);i++;
        }
        if(i==0)title.setText(term.length()>0?"没有匹配的应用":overview?"暂无最近任务":"暂无应用");
    }
}
