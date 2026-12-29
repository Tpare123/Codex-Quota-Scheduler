package app.quota.mobile;

import android.graphics.Color;
import android.net.Uri;
import android.os.*;
import android.view.*;
import android.webkit.*;
import android.widget.*;
import androidx.webkit.*;
import java.util.*;
import java.util.function.*;
import org.json.*;

final class Portal {
    static final String BASE="https://chatgpt.com", ACCOUNT=BASE+"/settings/account", LIST=BASE+"/scheduled", USAGE=BASE+"/settings/usage", CODEX_USAGE=BASE+"/codex/settings/usage";
    final MainActivity app;
    final JSONObject req;
    final String mode,email,profile,tag;
    final Handler timer=new Handler(Looper.getMainLooper());
    LinearLayout host;
    TextView label;
    WebView page,audit;
    boolean closed,committed,loading,retried,makingForm,usageReloaded;
    int generation;
    String chatScript,verify,create,clean,usage,notice,mutation;
    boolean changing(){return mode.equals("edit")||mode.equals("delete");}
    boolean background(){return "scanChats".equals(mode)||"chat".equals(mode)||changing()||"create".equals(mode)||
        ("sync".equals(mode)||"check".equals(mode))&&req.optBoolean("background");}
    Portal(MainActivity a,JSONObject j){
        app=a;req=j;mode=j.optString("mode");email=j.optString("email");profile="q_"+j.optString("account");tag=j.optString("tag");
    }
    static boolean at(WebView w,String target){
        if(w==null||w.getUrl()==null)return false;
        Uri uri=Uri.parse(w.getUrl());
        return ("https://chatgpt.com"+uri.getPath()).replaceAll("/$","").equals(target)&&
            "https".equals(uri.getScheme())&&"chatgpt.com".equals(uri.getHost())&&uri.getPort()==-1;
    }
    WebView view(){
        if(!WebViewFeature.isFeatureSupported(WebViewFeature.MULTI_PROFILE))throw new IllegalStateException();
        WebView v=new WebView(app);WebViewCompat.setProfile(v,profile);
        WebSettings s=v.getSettings();
        s.setAllowFileAccess(false);s.setAllowContentAccess(false);s.setJavaScriptEnabled(true);s.setDomStorageEnabled(true);
        s.setMixedContentMode(WebSettings.MIXED_CONTENT_NEVER_ALLOW);s.setSupportMultipleWindows(false);
        s.setUseWideViewPort(true);s.setLoadWithOverviewMode(true);s.setBuiltInZoomControls(true);s.setDisplayZoomControls(false);
        v.setWebViewClient(new WebViewClient(){
            public WebResourceResponse shouldInterceptRequest(WebView w,WebResourceRequest r){return app.intercept(r,req);}
            @Override public void onPageFinished(WebView w,String url){
                if(!closed&&notice!=null&&(at(w,LIST)||at(w,ACCOUNT)||at(w,USAGE)||at(w,CODEX_USAGE)))w.evaluateJavascript(notice,null);
            }
            public boolean shouldOverrideUrlLoading(WebView w,WebResourceRequest r){
                Uri u=r.getUrl();String h=u.getHost();
                return !"https".equals(u.getScheme())||h==null||!(h.equals("chatgpt.com")||h.endsWith(".chatgpt.com")||h.equals("openai.com")||h.endsWith(".openai.com")||h.equals("accounts.google.com")||h.equals("appleid.apple.com")||h.equals("login.live.com")||h.equals("login.microsoftonline.com"));
            }
            public void onReceivedError(WebView w,WebResourceRequest r,WebResourceError e){
                if(closed||!r.isForMainFrame()||(w!=page&&w!=audit))return;
                int code=e.getErrorCode();
                String target=r.getUrl().toString();
                boolean readOnly="GET".equals(r.getMethod())&&Arrays.asList(ACCOUNT,USAGE,CODEX_USAGE).contains(target);
                if(mode.equals("sync")&&!retried&&readOnly&&
                   (code==ERROR_CONNECT||code==ERROR_IO||code==ERROR_TIMEOUT||code==ERROR_HOST_LOOKUP||code==ERROR_FAILED_SSL_HANDSHAKE)){
                    retried=true;loading=true;generation++;
                    status("连接中断，正在重试同步…");
                    later(1600,()->{WebView old=audit;audit=null;destroy(old);identify();});
                    return;
                }
                String problem=code==ERROR_FAILED_SSL_HANDSHAKE?"安全连接失败":code==ERROR_HOST_LOOKUP?"无法解析域名":code==ERROR_TIMEOUT?"连接超时":"网络连接失败";
                finish("network",problem+"（"+code+"），请检查网络和本应用的代理设置");
            }
        });return v;
    }
    void start()throws Exception{
        if(!profile.matches("q_[a-f0-9]{24}")||email.isEmpty()){finish("error","请先补充该账号邮箱");return;}
        if(!WebViewFeature.isFeatureSupported(WebViewFeature.MULTI_PROFILE)){
            finish("error","当前 WebView 无法隔离账号，请更新 Android System WebView。");return;
        }
        chatScript=app.script("chat.js").trim();mutation=app.script("mutate.js").trim();verify=app.script("verify.js").trim();create=app.script("scheduled.js");clean=app.script("cleanup.js").trim();usage=app.script("usage.js");notice=app.script("app-prompt.js");
        host=new LinearLayout(app);host.setOrientation(LinearLayout.VERTICAL);host.setBackgroundColor(Color.WHITE);
        LinearLayout bar=new LinearLayout(app);bar.setGravity(Gravity.CENTER_VERTICAL);
        label=new TextView(app);label.setTextColor(Color.rgb(21,49,88));label.setPadding(24,12,12,12);
        bar.addView(label,new LinearLayout.LayoutParams(0,-2,1));
        Button retry=new Button(app);retry.setText("核对账号");retry.setOnClickListener(v->{if(!loading&&!committed)identify();});bar.addView(retry);
        Button close=new Button(app);close.setText("关闭");close.setOnClickListener(v->finish("cancel",""));bar.addView(close);host.addView(bar);
        page=view();host.addView(page,new LinearLayout.LayoutParams(-1,0,1));
        if(background()){
            host.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO_HIDE_DESCENDANTS);
            host.setDescendantFocusability(ViewGroup.FOCUS_BLOCK_DESCENDANTS);
            app.root.addView(host,0);
            timer.postDelayed(()->{if(!closed)finish("timeout","同步超时，请检查网络后刷新");},90000);
        }else app.root.addView(host);
        identify();
    }
    void status(String s){if(!closed)label.setText(email+"\n"+s);}
    void later(int delay,Runnable r){
        int seq=generation;
        timer.postDelayed(()->{if(!closed&&seq==generation)r.run();},delay);
    }
    static Object parse(String value){
        try{return new JSONTokener(value).nextValue();}catch(Exception e){return null;}
    }
    void js(WebView w,String src,Consumer<Object> next){
        if(closed)return;int seq=generation;
        w.evaluateJavascript(src,s->{if(!closed&&generation==seq)next.accept(parse(s));});
    }
    static final String EMAIL="(()=>{if(location.origin!=='https://chatgpt.com'||location.pathname.replace(/\\/$/,'')!='/settings/account')return '';const m=document.querySelector('main,[role=main]');const a=[...new Set((m?.innerText.match(/[a-z0-9_.+%-]+@[a-z0-9.-]+\\.[a-z]{2,}/ig)||[]).map(s=>s.toLowerCase()))];return a.length===1?a[0]:''})()";
    void authenticate(WebView v,int retries,Runnable ok){
        if(retries==0){
            if(background()){finish("login","未能识别官网账号，请检查网络或在账号管理中重新登录");return;}
            if(v==page){loading=false;status("页面未就绪，登录或恢复网络后点「核对账号」");}else finish("login","");
            return;
        }
        Runnable wait=()->later(500,()->authenticate(v,retries-1,ok));
        if(!at(v,ACCOUNT)){wait.run();return;}
        js(v,EMAIL,result->{
            if(!(result instanceof String)||result.equals("")){wait.run();return;}
            if(!at(v,ACCOUNT)||!email.equalsIgnoreCase((String)result)){
                if(v==page&&!background()){loading=false;status("账号不符，请切换后核对");}else finish("wrong","");
                return;
            }
            ok.run();
        });
    }
    void identify(){
        generation++;loading=true;status("正在核对官网账号…");page.loadUrl(ACCOUNT);
        later(700,()->authenticate(page,40,()->{
            if(mode.equals("sync")){
                status("读取用量设置…");page.loadUrl(USAGE);later(900,()->readUsage(50,false));
            }else{
                if(mode.equals("scanChats")){
                    page.loadUrl(BASE+"/");later(1100,()->inventory(45,"",0));return;
                }
                if(!tag.matches("SQ-[A-F0-9]{10}")){finish("error","无效任务编号");return;}
                if(mode.equals("chat")){
                    page.loadUrl(BASE+"/");later(4200,()->chat(0,""));return;
                }
                list();
            }
        }));
    }
    void recheck(Runnable ok){
        destroy(audit);audit=view();
        // The site renders rows only when the list has a visible viewport.
        audit.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO_HIDE_DESCENDANTS);
        audit.setFocusable(false);
        app.root.addView(audit,0,new FrameLayout.LayoutParams(-1,-1));
        audit.loadUrl(ACCOUNT);later(600,()->authenticate(audit,32,ok));
    }
    void readUsage(int n,boolean fallback){
        if(n==0){
            if(!usageReloaded){
                usageReloaded=true;
                status("用量页尚未返回数据，正在重新加载…");
                page.loadUrl(USAGE);
                later(1100,()->readUsage(46,false));return;
            }
            if(fallback){finish("unknown","官网未返回额度，请检查网络或登录状态");return;}
            status("尝试 Codex 用量页…");page.loadUrl(CODEX_USAGE);
            later(900,()->readUsage(28,true));return;
        }
        js(page,usage,v->{
            if(v instanceof JSONObject&&(at(page,USAGE)||at(page,CODEX_USAGE))){
                JSONObject result=(JSONObject)v;
                JSONObject f=result.optJSONObject("five"),w=result.optJSONObject("week");
                if(n>1&&(f==null||w==null||f.optLong("reset")==0||w.optLong("reset")==0)){
                    status("正在核对剩余量与重置时间…");later(550,()->readUsage(n-1,fallback));return;
                }
                recheck(()->{try{req.put("five",((JSONObject)v).opt("five")).put("week",((JSONObject)v).opt("week"));}catch(Exception ignored){}finish("usage","");});
            }else later(450,()->readUsage(n-1,fallback));
        });
    }
    void list(){
        generation++;makingForm=false;status("正在核验任务…");page.loadUrl(LIST);
        later(1100,()->probe(55,"",0));
        later(45000,()->{if(!makingForm)finish("timeout",committed?"已尝试提交，回查超时，请稍后检验":"官网核验超时，请稍后检验");});
    }
    String probeScript(String action){
        String layout=Arrays.asList("preflight","check","locate").contains(action)?
            "(()=>{if(location.origin!=='https://chatgpt.com'||location.pathname!='/scheduled'||innerWidth>=900)return;"+
            "const meta=document.querySelector('meta[name=viewport]');if(meta&&!meta.dataset.quotaWide){meta.dataset.quotaWide='1';meta.content='width=1080,minimum-scale=0.2,user-scalable=yes'}})();":"";
        return notice+";\n"+layout+verify+"("+args(action)+")";
    }
    JSONObject args(String action){
        JSONObject o=new JSONObject();
        try{o.put("action",action).put("tag",tag).put("tagRequired",true).put("days",req.optInt("days")).put("due",req.optLong("due"))
            .put("mode",mode).put("priorDue",req.optLong("priorDue")).put("priorDays",req.optInt("priorDays"));}catch(Exception ignored){}
        return o;
    }
    void probe(int n,String last,int count){
        if(n==0){finish("timeout","");return;}
        boolean making=mode.equals("create")&&!committed;
        js(page,probeScript(making||mode.equals("delete")?"preflight":mode.equals("manage")?"locate":"check"),v->{
            String result=String.valueOf(v);
            if(at(page,LIST))js(page,"!!window.__quotaNoticeDismissed",dismissed->{
                if(Boolean.TRUE.equals(dismissed)&&!makingForm)status("已关闭打开应用提示，正在核验…");
            });
            if("unknown".equals(result)&&n>12){later(520,()->probe(n-1,"",0));return;}
            if(mode.equals("manage")&&at(page,LIST)&&!Arrays.asList("loading","outside","null").contains(result)){
                generation++;
                status("管理完成后关闭，返回计划页核验");return;
            }
            boolean clear="empty".equals(result)||"absent".equals(result);
            int same=result.equals(last)?count+1:1;
            if(!at(page,LIST)||(!"unknown".equals(result)&&same<(clear?4:2))||result.equals("loading")||result.equals("outside")||result.equals("null")){
                later(520,()->probe(n-1,result,same));return;
            }
            if(changing()&&!committed&&"completedNoTime".equals(result)&&req.optLong("priorDue")>0
                &&req.optInt("days")==0&&req.optInt("priorDays")==0){
                recheck(()->finish(result,""));return;
            }
            if(changing()&&!committed){
                if(mode.equals("edit")&&Arrays.asList("found","paused").contains(result)){
                    recheck(()->finish(result,""));return;
                }
                generation++;makingForm=true;change();return;
            }
            if(mode.equals("delete")){
                recheck(()->finish(clear?"deleted":"deleteUnknown",""));return;
            }
            if(making&&clear){fill();return;}
            if(mode.equals("clean")){
                generation++;
                if(!result.equals("done")&&!result.equals("completedNoTime")){finish("error","未确认任务已完成，已保留");return;}
                recheck(()->cleanup(0));return;
            }
            if(result.equals("partial")&&req.optInt("days")>0){generation++;week("openWeek",12);return;}
            recheck(()->finish(result,""));
        });
    }
    void week(String action,int n){
        if(n==0||!at(page,LIST)){finish("partial","");return;}
        js(page,probeScript(action),v->{
            String code=String.valueOf(v);
            if(Arrays.asList("found","rule","paused").contains(code)){recheck(()->finish(code,""));return;}
            later(400,()->week(code.equals("opening")?"inspectWeek":code.equals("reading")?"readWeek":action,n-1));
        });
    }
    void change(){
        String form="SHIQI_EDIT=>{const SHIQI_DESKTOP_TASK="+req.optLong("due")+",SHIQI_REPEAT="+req.optInt("days")+
            ",SHIQI_TAG="+JSONObject.quote(tag)+",SHIQI_COMMIT=true;\n"+create+"\n}";
        js(page,mutation+"("+args("change")+","+verify+","+form+")",r->{
            if(!"started".equals(r)){finish(r instanceof String?(String)r:"blocked","");return;}
            later(350,()->changeReady(100));
        });
    }
    void changeReady(int n){
        if(n==0||!at(page,LIST)){finish("timeout","未能确认原任务，已停止");return;}
        js(page,"window.sqChange?.status",state->{
            if("preparing".equals(state)){later(350,()->changeReady(n-1));return;}
            if(!"ready".equals(state)){finish("blocked","");return;}
            recheck(()->{
                if(committed||!at(page,LIST)||mode.equals("edit")&&req.optLong("due")<=System.currentTimeMillis()/1000){
                    finish("blocked","");return;
                }
                committed=true;
                js(page,"window.sqChange?.commit?.()===true",ok->{
                    if(!Boolean.TRUE.equals(ok)){finish("blocked","");return;}
                    later(4200,this::readBack);
                });
            });
        });
    }
    void fill(){
        makingForm=true;status("核对时间、时区和模型…");
        String script="(()=>{const SHIQI_DESKTOP_TASK="+req.optLong("due")+",SHIQI_REPEAT="+req.optInt("days")+",SHIQI_TAG="+JSONObject.quote(tag)+",SHIQI_COMMIT=true;\n"+create+"\n})()";
        js(page,script,v->later(450,()->ready(100)));
    }
    void ready(int n){
        if(n==0||!at(page,LIST)){finish("timeout","官网表单未就绪，未提交");return;}
        js(page,"(()=>{const s=document.getElementById('sq-active');return s?[!!s.sqCommit,s.dataset.message]:[]})()",r->{
            if(!(r instanceof JSONArray)){finish("error","官网表单不可用");return;}
            JSONArray arr=(JSONArray)r;
            if(arr.optString(1).startsWith("未提交")){finish("error",arr.optString(1));return;}
            if(!arr.optBoolean(0)){later(500,()->ready(n-1));return;}
            status("提交前再次核对账号和时段…");
            recheck(()->{audit.loadUrl(LIST);later(850,()->preflight(48,0));});
        });
    }
    void preflight(int n,int count){
        if(n==0){finish("timeout","提交前复查列表超时，未提交");return;}
        js(audit,probeScript("preflight"),r->{
            if(!at(audit,LIST)||Arrays.asList("loading","null","outside").contains(String.valueOf(r))){later(500,()->preflight(n-1,0));return;}
            if(!"empty".equals(r)&&!"absent".equals(r)){finish(String.valueOf(r),"");return;}
            if(count<3){later(450,()->preflight(n-1,count+1));return;}
            recheck(()->{
                if(!at(page,LIST)||committed){finish("error","页面已变化");return;}
                js(app.ui,"window.reserve("+JSONObject.quote(req.optString("account"))+","+JSONObject.quote(req.optString("id"))+","+req.optLong("due")+")",ok->{
                    if(!Boolean.TRUE.equals(ok)){finish("error","未通过本机防重检查");return;}
                    committed=true;
                    js(page,"(()=>{const s=document.getElementById('sq-active');return !!s?.sqCommit?.()})()",sent->{
                        if(Boolean.FALSE.equals(sent)){finish("unsent","表单已变化，未提交");return;}
                        if(Boolean.TRUE.equals(sent))try{req.put("submitted",true);}catch(Exception ignored){}
                        status("已尝试提交，正在独立回查…");later(4800,this::readBack);
                    });
                });
            });
        });
    }
    void readBack(){
        // Keep the submitted form intact while checking the list in a separate page.
        if(!committed||closed)return;
        destroy(audit);
        audit=page;
        audit.setVisibility(View.GONE);
        page=view();
        host.addView(page,new LinearLayout.LayoutParams(-1,0,1));
        list();
    }
    void inventory(int n,String last,int stable){
        if(n<=0){finish("timeout","侧栏为空或尚未加载，数量未核实");return;}
        if(!at(page,BASE)){later(700,()->inventory(n-1,"",0));return;}
        String wide="(()=>{const m=document.querySelector('meta[name=viewport]');if(m)m.content='width=1160,initial-scale=0.32'})();";
        js(page,wide+chatScript+"({action:'inventory'})",v->{
            String text=String.valueOf(v);
            int count=text.startsWith("scan:")&&text.equals(last)?stable+1:0;
            if(count<3){later(700,()->inventory(n-1,text,count));return;}
            recheck(()->{
                try{req.put("matches",text.substring(5));}catch(Exception ex){finish("error","");return;}
                finish("scanned","");
            });
        });
    }
    int chatAttempts;
    void chat(int stage,String path){
        String action=new String[]{"find","open","request","protect","confirm"}[stage];
        if(!at(page,BASE+path)){
            if(stage<2&&chatAttempts++<20){later(450,()->chat(stage,path));return;}
            finish("skip","");return;
        }
        String wide="(()=>{const m=document.querySelector('meta[name=viewport]');if(m)m.content='width=1160,initial-scale=0.32'})();";
        if(stage==0)js(page,wide,v->later(900,()->chatStep(stage,path,action)));
        else chatStep(stage,path,action);
    }
    void chatStep(int stage,String path,String action){
        if(!at(page,BASE+path)){finish("skip","");return;}
        String targetPath=req.optString("chatPath","");
        if(!targetPath.matches("/c/[a-fA-F0-9-]{36}")||(stage>0&&!targetPath.equals(path))){finish("skip","");return;}
        String src=chatScript+"({action:'"+action+"',tag:'"+tag+"',id:'"+targetPath+"',strict:"+req.optBoolean("strict",true)+"})";
        js(page,src,v->{
            if(stage==0&&String.valueOf(v).matches("/c/[a-fA-F0-9-]{36}")){
                String target=String.valueOf(v);
                js(page,chatScript+"({action:'visit',tag:'"+tag+"',id:'"+target+"'})",clicked->{
                    if(!"ok".equals(clicked)){finish("skip","");return;}
                    chatAttempts=0;later(250,()->chat(1,target));
                });return;
            }
            if(!"ok".equals(v)){
                if(stage<2&&chatAttempts++<42){later(480,()->chatStep(stage,path,action));return;}
                finish("skip","");return;
            }
            if(stage==4){later(2200,()->finish("chatSent",""));return;}
            later(850,()->{if(stage==3)recheck(()->chat(4,path));else chat(2,path);});
        });
    }
    void cleanup(int i){
        String[] stages={"open","menu","delete","confirm"};
        String[] good={"opened","menu","requested","confirmed"};
        if(!at(page,LIST)){finish("error","官网已变化，清理中止");return;}
        if(i==4){page.loadUrl(LIST);later(2200,()->gone(24,0));return;}
        js(page,clean+"("+args(stages[i])+")",r->{
            if(!(r instanceof JSONObject)||!good[i].equals(((JSONObject)r).optString("state"))){finish("error","未确认唯一归属，停止清理");return;}
            later(1200,()->{if(i==1)recheck(()->cleanup(2));else cleanup(i+1);});
        });
    }
    void gone(int n,int same){
        if(n==0){finish("unknown","清理结果未知");return;}
        js(page,probeScript("preflight"),r->{
            int count="empty".equals(r)||"absent".equals(r)?same+1:0;
            if(count>=4)recheck(()->finish("cleaned",""));else later(450,()->gone(n-1,count));
        });
    }
    void finish(String code,String message){
        if(closed)return;
        try{req.put("code",code).put("message",message);}catch(Exception ignored){}
        dispose();app.web=null;app.call("portalResult",req);
    }
    void destroy(WebView v){if(v!=null){v.stopLoading();if(v.getParent() instanceof ViewGroup)((ViewGroup)v.getParent()).removeView(v);v.destroy();}}
    void dispose(){
        closed=true;timer.removeCallbacksAndMessages(null);destroy(audit);destroy(page);
        if(host!=null)app.root.removeView(host);
    }
}
