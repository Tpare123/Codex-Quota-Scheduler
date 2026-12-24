package app.quota.mobile;
import android.app.*;
import android.content.*;
import android.os.Build;
import org.json.*;

// Only notify about due follow-up checks. The official scheduler and the PC own execution.
public class Alarm extends BroadcastReceiver {
    static boolean exact(Context c){
        return Build.VERSION.SDK_INT<31||c.getSystemService(AlarmManager.class).canScheduleExactAlarms();
    }
    static final String FIRE="app.quota.mobile.REVIEW";
    static void schedule(Context c){
        try {
            AlarmManager am=c.getSystemService(AlarmManager.class);
            PendingIntent pi=PendingIntent.getBroadcast(c,10,new Intent(c,Alarm.class).setAction(FIRE),PendingIntent.FLAG_IMMUTABLE|PendingIntent.FLAG_UPDATE_CURRENT);
            long next=Long.MAX_VALUE,now=System.currentTimeMillis();
            JSONArray accounts=new JSONObject(c.getSharedPreferences("quota",0).getString("state","{}")).optJSONArray("accounts");
            if(accounts!=null)for(int i=0;i<accounts.length();i++){
                JSONArray tasks=accounts.getJSONObject(i).getJSONArray("tasks");
                for(int j=0;j<tasks.length();j++){
                    JSONObject t=tasks.getJSONObject(j);
                    if(!"cloud".equals(t.optString("source"))||t.optBoolean("archived")||t.optBoolean("paused")||t.optInt("days")!=0)continue;
                    if(!t.optBoolean("confirmed")&&!t.optBoolean("pending"))continue;
                    long due=t.optLong("due")+120000;
                    if(due>now)next=Math.min(next,due);
                }
            }
            am.cancel(pi);
            if(next==Long.MAX_VALUE)return;
            if(exact(c))try{am.setExactAndAllowWhileIdle(AlarmManager.RTC_WAKEUP,next,pi);return;}catch(SecurityException ignored){}
            am.setAndAllowWhileIdle(AlarmManager.RTC_WAKEUP,next,pi);
        }catch(Exception ignored){}
    }
    @Override public void onReceive(Context c,Intent intent){
        if(FIRE.equals(intent.getAction())){
            NotificationManager n=c.getSystemService(NotificationManager.class);
            n.createNotificationChannel(new NotificationChannel("review","执行核验",NotificationManager.IMPORTANCE_DEFAULT));
            PendingIntent action=PendingIntent.getActivity(c,1,new Intent(c,MainActivity.class).setFlags(Intent.FLAG_ACTIVITY_SINGLE_TOP),PendingIntent.FLAG_IMMUTABLE);
            if(n.areNotificationsEnabled())n.notify(10,new Notification.Builder(c,"review").setSmallIcon(R.drawable.ic_quota)
              .setContentTitle("计划时间已到").setContentText("打开调度器核验云端执行记录").setAutoCancel(true).setContentIntent(action).build());
        }
        schedule(c);
    }
}
