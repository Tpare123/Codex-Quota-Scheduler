package app.quota.mobile;
import android.app.*;
import android.content.*;
import android.graphics.*;
import android.net.*;
import android.os.*;
import android.view.*;
import android.webkit.*;
import android.widget.*;
import androidx.webkit.*;
import java.io.*;
import java.nio.charset.StandardCharsets;
import java.util.*;
import org.json.*;

public class MainActivity extends Activity {
    FrameLayout root;
    WebView ui;
    Portal web;
    boolean alive=true;
    static final String ORIGIN="https://appassets.androidplatform.net/";
    static final Set<String> FILES=new HashSet<>(Arrays.asList("index.html","style.css","app.js","core.js"));
    static String read(InputStream in)throws IOException{
        try(InputStream src=in;ByteArrayOutputStream out=new ByteArrayOutputStream()){
            byte[] buf=new byte[8192];int n;while((n=src.read(buf))!=-1)out.write(buf,0,n);
            return out.toString("UTF-8");
        }
    }
    String script(String file)throws IOException{return read(getAssets().open(file));}
    @Override public void onCreate(Bundle b){
        super.onCreate(b);
        root=new FrameLayout(this);
        setContentView(root);
        boolean dark=(getResources().getConfiguration().uiMode&48)==32;
        root.setBackgroundColor(Color.parseColor(dark?"#0e1727":"#f2f5fa"));
        if(Build.VERSION.SDK_INT>=30){
            getWindow().setDecorFitsSystemWindows(false);
            int flags=WindowInsetsController.APPEARANCE_LIGHT_STATUS_BARS|WindowInsetsController.APPEARANCE_LIGHT_NAVIGATION_BARS;
            getWindow().getInsetsController().setSystemBarsAppearance(dark?0:flags,flags);
            root.setOnApplyWindowInsetsListener((v,i)->{
                Insets z=i.getInsets(WindowInsets.Type.systemBars()|WindowInsets.Type.ime()|WindowInsets.Type.displayCutout());
                v.setPadding(z.left,z.top,z.right,z.bottom);return WindowInsets.CONSUMED;
            });
        }
        if(Build.VERSION.SDK_INT>=33)getOnBackInvokedDispatcher().registerOnBackInvokedCallback(0,this::back);
        WebView.setWebContentsDebuggingEnabled(BuildConfig.DEBUG);
        android.content.pm.PackageInfo runtime=WebView.getCurrentWebViewPackage();
        if(runtime==null||runtime.versionName==null||!runtime.versionName.matches("(?:8[7-9]|9[0-9]|[1-9][0-9]{2,})\\..*")){
            TextView error=new TextView(this);
            error.setText("请在系统应用商店更新 Android System WebView 或 Chrome 后重新打开。界面需要 WebView 87 以上，独立登录还需要支持多配置文件。");
            error.setPadding(54,64,54,64);error.setGravity(Gravity.CENTER);
            error.setTextColor(dark?Color.WHITE:Color.BLACK);root.addView(error);return;
        }
        ui=new WebView(this);root.addView(ui);
        WebSettings s=ui.getSettings();
        s.setJavaScriptEnabled(true);s.setAllowFileAccess(false);s.setAllowContentAccess(false);
        s.setMixedContentMode(WebSettings.MIXED_CONTENT_NEVER_ALLOW);
        s.setTextZoom(Math.min(160,Math.max(90,Math.round(getResources().getConfiguration().fontScale*100))));
        ui.setWebViewClient(new WebViewClient(){
            public boolean shouldOverrideUrlLoading(WebView view,WebResourceRequest req){return true;}
            public WebResourceResponse shouldInterceptRequest(WebView view,WebResourceRequest req){
                String url=req.getUrl().toString();
                if(url.startsWith(ORIGIN)){
                    String f=url.substring(ORIGIN.length());
                    if(FILES.contains(f))try{
                        return new WebResourceResponse(f.endsWith("html")?"text/html":f.endsWith("css")?"text/css":"application/javascript","UTF-8",getAssets().open(f));
                    }catch(IOException ignored){}
                }
                return new WebResourceResponse("text/plain","UTF-8",403,"Denied",null,null);
            }
        });
        ui.addJavascriptInterface(new Device(),"Device");
        ui.loadUrl(ORIGIN+"index.html");
        Alarm.schedule(this);
    }
    WebResourceResponse intercept(WebResourceRequest request,JSONObject spec){return null;}
    SharedPreferences prefs(){return getSharedPreferences("quota",MODE_PRIVATE);}
    void call(String fn,JSONObject value){
        runOnUiThread(()->{if(alive)ui.evaluateJavascript("window."+fn+"("+value+")",null);});
    }
    private boolean stopped;
    @Override protected void onStop(){stopped=true;super.onStop();}
    @Override protected void onStart(){
        super.onStart();
        if(stopped&&ui!=null&&web==null)ui.evaluateJavascript("window.syncOnOpen?.()",null);
        stopped=false;
    }
    void back(){
        if(ui==null){finish();return;}
        if(web!=null&&!web.background()){web.finish("cancel","");return;}
        ui.evaluateJavascript("window.back?.()",r->{if(!"true".equals(r))moveTaskToBack(true);});
    }
    // Android 13+ registers OnBackInvokedCallback in onCreate. Only older OS versions use this path.
    @android.annotation.SuppressLint("GestureBackNavigation")
    @Override public void onBackPressed(){if(Build.VERSION.SDK_INT<33)back();else super.onBackPressed();}
    @Override public void onDestroy(){
        alive=false;if(web!=null)web.dispose();
        if(ui!=null){ui.removeJavascriptInterface("Device");root.removeView(ui);ui.destroy();}super.onDestroy();
    }
    boolean darkMode(){return (getResources().getConfiguration().uiMode&48)==32;}
    @Override public void onConfigurationChanged(android.content.res.Configuration c){
        super.onConfigurationChanged(c);
        boolean dark=darkMode();
        root.setBackgroundColor(Color.parseColor(dark?"#0e1727":"#f2f5fa"));
        if(Build.VERSION.SDK_INT>=30){
            int flags=WindowInsetsController.APPEARANCE_LIGHT_STATUS_BARS|WindowInsetsController.APPEARANCE_LIGHT_NAVIGATION_BARS;
            getWindow().getInsetsController().setSystemBarsAppearance(dark?0:flags,flags);
        }
        if(ui!=null)ui.evaluateJavascript("window.applyTheme?.()",null);
    }
    final class Device {
        @JavascriptInterface public String version(){return BuildConfig.VERSION_NAME;}
        @JavascriptInterface public void openProject(String page){
            String url=Project.link(page);
            if(url==null)return;
            runOnUiThread(()->{
                try {startActivity(new Intent(Intent.ACTION_VIEW, Uri.parse(url)));}
                catch(ActivityNotFoundException e){Toast.makeText(MainActivity.this,"请先安装浏览器",Toast.LENGTH_SHORT).show();}
            });
        }
        @JavascriptInterface public void checkRelease(){Project.check(MainActivity.this);}

        @JavascriptInterface public boolean dark(){return darkMode();}
        @JavascriptInterface public String load(){return prefs().getString("state","null");}
        @JavascriptInterface public boolean save(String raw){
            try{
                new JSONObject(raw).getJSONArray("accounts");
                if(!prefs().edit().putString("state",raw).commit())return false;
                Alarm.schedule(MainActivity.this);return true;
            }catch(Exception e){return false;}
        }
        @JavascriptInterface public void copy(String text){
            runOnUiThread(()->getSystemService(ClipboardManager.class).setPrimaryClip(ClipData.newPlainText("任务说明",text)));
        }
        @JavascriptInterface public boolean exact(){return Alarm.exact(MainActivity.this);}
        @JavascriptInterface public void alarms(){
            runOnUiThread(()->{
                if(Build.VERSION.SDK_INT>=33&&checkSelfPermission(android.Manifest.permission.POST_NOTIFICATIONS)!=android.content.pm.PackageManager.PERMISSION_GRANTED){
                    requestPermissions(new String[]{android.Manifest.permission.POST_NOTIFICATIONS},11);return;
                }
                try{
                    if(!exact())startActivity(new Intent("android.settings.REQUEST_SCHEDULE_EXACT_ALARM",Uri.parse("package:"+getPackageName())));
                    else startActivity(new Intent("android.settings.APP_NOTIFICATION_SETTINGS").putExtra("android.provider.extra.APP_PACKAGE",getPackageName()));
                }catch(Exception e){Toast.makeText(MainActivity.this,"请在系统设置中允许通知和闹钟",Toast.LENGTH_LONG).show();}
            });
        }
        @JavascriptInterface public void cancelCreate(String account,String id,long due){
            runOnUiThread(()->{
                if(web!=null&&"create".equals(web.mode)&&!web.committed&&web.req.optString("account").equals(account)
                    &&web.req.optString("id").equals(id)&&web.req.optLong("due")==due)web.finish("cancel","");
            });
        }
        @JavascriptInterface public void portal(String json){
            runOnUiThread(()->{
                try{
                    if(web!=null)return;
                    web=new Portal(MainActivity.this,new JSONObject(json));web.start();
                }catch(Exception e){if(web!=null)web.finish("error","无法启用独立登录窗口，请更新 Android System WebView");else call("portalResult",new JSONObject());}
            });
        }
        @JavascriptInterface public void forget(String id){
            if(!id.matches("[0-9a-f]{24}"))return;
            runOnUiThread(()->{try{
                if(WebViewFeature.isFeatureSupported(WebViewFeature.MULTI_PROFILE))
                    ProfileStore.getInstance().deleteProfile("q_"+id);
            }catch(Exception e){Toast.makeText(MainActivity.this,"请退出应用后在系统设置清除网站数据",Toast.LENGTH_LONG).show();}});
        }
        @JavascriptInterface public void pc(String request){new Thread(()->Computer.run(MainActivity.this,request)).start();}
        @JavascriptInterface public void unpair(){Computer.forget(MainActivity.this);}
    }
}
