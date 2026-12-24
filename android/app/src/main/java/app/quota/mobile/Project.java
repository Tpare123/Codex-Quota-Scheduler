package app.quota.mobile;

import java.net.URL;
import java.io.ByteArrayOutputStream;
import java.io.InputStream;
import java.io.IOException;
import java.util.concurrent.atomic.AtomicBoolean;
import javax.net.ssl.HttpsURLConnection;
import org.json.JSONObject;
import org.json.JSONArray;
import org.json.JSONException;

final class Project {
    private static final String REPO="Tpare123/Codex-Quota-Scheduler";
    private static final String HOME="https://github.com/"+REPO;
    private static final AtomicBoolean running=new AtomicBoolean();

    static String link(String page){
        switch(page){
            case "home": return HOME;
            case "author": return "https://github.com/Tpare123";
            case "issues": return HOME+"/issues/new/choose";
            case "latest": return HOME+"/releases/latest";
            case "releases": return HOME+"/releases";
            default: return null;
        }
    }
    static JSONObject read() throws IOException,JSONException {
        HttpsURLConnection c=(HttpsURLConnection)new URL("https://api.github.com/repos/"+REPO+"/releases/latest").openConnection();
        try {
            c.setInstanceFollowRedirects(false);
            c.setUseCaches(false);
            c.setConnectTimeout(10000);
            c.setReadTimeout(15000);
            c.setRequestProperty("User-Agent","CodexQuotaScheduler");
            int code=c.getResponseCode();
            if(code==403||code==429)return new JSONObject().put("error","rate");
            if(code!=200)throw new IOException();
            try(InputStream in=c.getInputStream()){
                ByteArrayOutputStream out=new ByteArrayOutputStream();
                byte[] block=new byte[8192];
                int n;
                while((n=in.read(block))!=-1){
                    if(out.size()+n>1048576)throw new IOException();
                    out.write(block,0,n);
                }
                JSONObject data=new JSONObject(out.toString("UTF-8"));
                String tag=data.getString("tag_name");
                if(!data.getBoolean("draft")&&!data.getBoolean("prerelease")&&tag.matches("v(0|[1-9][0-9]{0,7})(\\.(0|[1-9][0-9]{0,7})){2}")){
                    String version=tag.substring(1);
                    JSONArray assets=data.getJSONArray("assets");
                    for(int i=0;i<assets.length();i++){
                        if(("CodexQuotaScheduler-"+version+"-Android.apk").equals(assets.getJSONObject(i).optString("name")))
                            return new JSONObject().put("version",version);
                    }
                }
                return new JSONObject().put("error","asset");
            }
        } finally {c.disconnect();}
    }
    static void check(MainActivity app){
        if(!running.compareAndSet(false,true))return;
        new Thread(()->{
            JSONObject reply;
            try {reply=read();}
            catch(Exception e){reply=new JSONObject();}
            finally {running.set(false);}
            app.call("projectResult",reply);
        },"ReleaseCheck").start();
    }
}
