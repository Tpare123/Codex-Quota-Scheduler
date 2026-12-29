package app.quota.mobile;
import android.webkit.*;
import android.os.Bundle;
import org.json.*;
import java.io.*;
import java.nio.charset.StandardCharsets;
public class Simulation extends MainActivity {
    @Override public void onCreate(Bundle b){
        if(!prefs().contains("state"))prefs().edit().putString("state","{\"accounts\":[{\"id\":\"01234567890abcde12345678\",\"name\":\"离线模拟\",\"email\":\"demo@example.org\",\"tasks\":[],\"logs\":[],\"delays\":{\"five\":9,\"week\":18},\"clean\":{\"mode\":\"days\",\"count\":3}}]}").apply();
        super.onCreate(b);
    }
    @Override WebResourceResponse intercept(WebResourceRequest r,JSONObject spec){
        String page="<main>offline</main>";
        String path=r.getUrl().getPath();
        if("/settings/account".equals(path))page="<main>demo@example.org</main>";
        if("/settings/usage".equals(path)||"/codex/settings/usage".equals(path))page="<main>5 小时限额<br>68% 剩余<br>重置于 23:57<br>每周限额<br>91% 剩余<br>重置于 明天 21:17</main>";
        if("/scheduled".equals(path))try{
            page=script("sim.html").replace("DUE_SECONDS",Long.toString(spec.optLong("due")));
        }catch(IOException e){throw new RuntimeException(e);}
        return new WebResourceResponse("text/html","UTF-8",new ByteArrayInputStream(page.getBytes(StandardCharsets.UTF_8)));
    }
}
