package app.quota.mobile;
import android.security.keystore.*;
import android.util.Base64;
import java.io.*;
import java.net.*;
import java.security.*;
import java.security.cert.X509Certificate;
import java.security.cert.CertificateException;
import java.security.interfaces.RSAPublicKey;
import static java.nio.charset.StandardCharsets.UTF_8;
import java.util.*;
import javax.net.ssl.*;
import org.json.*;

final class Computer {
 static final String ALIAS="QuotaDevice1";
 static String b64(byte[] data){return Base64.encodeToString(data,Base64.NO_WRAP);}
 static String hex(byte[] data)throws Exception{
    StringBuilder out=new StringBuilder();
    for(byte b:MessageDigest.getInstance("SHA-256").digest(data))out.append(String.format(Locale.US,"%02X",b&255));
    return out.toString();
 }
 static KeyStore store()throws Exception{
    KeyStore s=KeyStore.getInstance("AndroidKeyStore");s.load(null);return s;
 }
 static void forget(MainActivity a){
    a.prefs().edit().remove("host").remove("pin").commit();
    try{store().deleteEntry(ALIAS);}catch(Exception ignored){}
 }
 static String line(InputStream s,int limit)throws IOException{
    ByteArrayOutputStream b=new ByteArrayOutputStream();int c;
    while((c=s.read())!=-1&&c!='\n'){
        if(b.size()>=limit)throw new IOException();if(c!='\r')b.write(c);
    }
    if(c<0)throw new EOFException();
    return b.toString("UTF-8");
 }
 static Map<String,String> discover() throws Exception{
    Map<String,String> hosts=new LinkedHashMap<>();
    String challenge="CQS1:"+UUID.randomUUID().toString().replace("-","");
    byte[] request=challenge.getBytes(UTF_8);
    Set<InetAddress> targets=new LinkedHashSet<>();
    targets.add(InetAddress.getByName("255.255.255.255"));
    try{
        for(NetworkInterface n:Collections.list(NetworkInterface.getNetworkInterfaces())){
            if(!n.isUp()||n.isLoopback())continue;
            for(InterfaceAddress i:n.getInterfaceAddresses())
                if(i.getBroadcast()!=null&&i.getAddress().isSiteLocalAddress())targets.add(i.getBroadcast());
        }
    }catch(Exception ignored){}
    try(DatagramSocket socket=new DatagramSocket()){
        socket.setBroadcast(true);socket.setSoTimeout(220);
        for(int attempt=0;attempt<2;attempt++){
            for(InetAddress to:targets){
                try{socket.send(new DatagramPacket(request,request.length,to,38467));}catch(IOException ignored){}
            }
            long end=android.os.SystemClock.elapsedRealtime()+750;
            while(android.os.SystemClock.elapsedRealtime()<end&&hosts.size()<16){
                DatagramPacket p=new DatagramPacket(new byte[128],128);
                try{socket.receive(p);}catch(SocketTimeoutException timeout){continue;}
                String reply=new String(p.getData(),0,p.getLength(),UTF_8);
                if(p.getPort()==38467&&p.getAddress() instanceof Inet4Address&&p.getAddress().isSiteLocalAddress()
                    &&reply.matches(challenge+":[A-F0-9]{64}"))
                    hosts.put(p.getAddress().getHostAddress(),reply.substring(challenge.length()+1));
            }
        }
    }
    return hosts;
 }
 static JSONObject send(MainActivity a,JSONObject data)throws Exception{
    boolean pair="pair".equals(data.getString("op"));
    String host=pair?data.getString("host"):a.prefs().getString("host","");
    if(pair&&host.isEmpty()){
        Map<String,String> available=discover();
        if(available.size()!=1)return new JSONObject().put("op","discover").put("hosts",new JSONArray(available.keySet()));
        host=available.keySet().iterator().next();
    }
    if(!host.matches("[0-9]{1,3}(\\.[0-9]{1,3}){3}"))throw new IllegalArgumentException("请输入电脑的局域网 IPv4 地址");
    InetAddress address=InetAddress.getByName(host);
    if(!address.isSiteLocalAddress())throw new IllegalArgumentException("请使用局域网地址");
    if(BuildConfig.DEBUG&&host.equals("10.0.2.2"))address=InetAddress.getByName("127.0.0.1");
    String pin=a.prefs().getString("pin","");
    if(!pair&&pin.isEmpty())throw new IllegalArgumentException("请重新配对电脑");
    KeyStore ks=store();
    if(!ks.containsAlias(ALIAS)){
        if(!pair)throw new IllegalArgumentException("请重新配对电脑");
        KeyPairGenerator g=KeyPairGenerator.getInstance("RSA","AndroidKeyStore");
        g.initialize(new KeyGenParameterSpec.Builder(ALIAS,KeyProperties.PURPOSE_SIGN)
            .setKeySize(2048).setDigests(KeyProperties.DIGEST_SHA256)
            .setSignaturePaddings(KeyProperties.SIGNATURE_PADDING_RSA_PKCS1).build());
        g.generateKeyPair();
    }
    RSAPublicKey pub=(RSAPublicKey)ks.getCertificate(ALIAS).getPublicKey();
    byte[] mod=pub.getModulus().toByteArray();
    String modulus=b64(Arrays.copyOfRange(mod,mod.length-256,mod.length));
    SSLContext ctx=SSLContext.getInstance("TLS");
    ctx.init(null,new TrustManager[]{new X509TrustManager(){
        public X509Certificate[] getAcceptedIssuers(){return new X509Certificate[0];}
        public void checkClientTrusted(X509Certificate[] cs,String t)throws CertificateException{throw new CertificateException();}
        public void checkServerTrusted(X509Certificate[] cs,String t)throws CertificateException{
            if(cs==null||cs.length!=1)throw new CertificateException();
            cs[0].checkValidity();
            try{
                cs[0].verify(cs[0].getPublicKey());
                if(!pair&&!pin.equals(hex(cs[0].getEncoded())))throw new CertificateException();
            }catch(Exception ex){throw new CertificateException(ex);}
        }
    }},null);
    try(SSLSocket socket=(SSLSocket)ctx.getSocketFactory().createSocket()){
        socket.setEnabledProtocols(new String[]{"TLSv1.2"});socket.connect(new InetSocketAddress(address,38467),5000);
        socket.setSoTimeout(pair?65000:45000);socket.startHandshake();
        String fingerprint=hex(socket.getSession().getPeerCertificates()[0].getEncoded());
        if(!pair&&!pin.equals(fingerprint))throw new SSLPeerUnverifiedException("changed");
        InputStream in=new BufferedInputStream(socket.getInputStream());
        String nonce=line(in,80);
        if(!nonce.matches("[A-F0-9]{64}"))throw new IOException();
        if(pair){
            String code=hex((fingerprint+modulus+nonce).getBytes(UTF_8)).substring(0,10);
            a.runOnUiThread(()->{if(a.alive)a.ui.evaluateJavascript("window.pairCode('"+code+"')",null);});
        }
        data.put("zone",TimeZone.getDefault().getID()).put("offset",TimeZone.getDefault().getOffset(System.currentTimeMillis())/60000);
        String body=b64(data.toString().getBytes(UTF_8));
        Signature signer=Signature.getInstance("SHA256withRSA");
        signer.initSign((PrivateKey)ks.getKey(ALIAS,null));
        signer.update((fingerprint+nonce+body).getBytes(UTF_8));
        String payload=modulus+" "+b64(signer.sign())+" "+body+"\n";
        socket.getOutputStream().write(payload.getBytes(UTF_8));
        JSONObject result=new JSONObject(line(in,4194304));
        if(pair&&result.optBoolean("ok")){
            a.prefs().edit().putString("host",host).putString("pin",fingerprint).commit();result.put("host",host);
        }
        return result;
    }
 }
 static void run(MainActivity a,String request){
    JSONObject response=new JSONObject();
    try{
        JSONObject cmd=new JSONObject(request);
        String op=cmd.getString("op");
        if("discover".equals(op)){
            String pin=a.prefs().getString("pin","");
            Map<String,String> hosts=discover();
            for(Map.Entry<String,String> entry:hosts.entrySet())if(entry.getValue().equals(pin)){
                a.prefs().edit().putString("host",entry.getKey()).apply();
                response=send(a,cmd.put("op","scan")).put("host",entry.getKey());
                a.call("pcResult",response);return;
            }
            response.put("op","discover").put("hosts",new JSONArray(hosts.keySet()));
        }else{
            try{response=send(a,cmd);}
            catch(IOException problem){
                // Only repeat a read. Never replay an execution or a write.
                if(!"scan".equals(op)&&!"refresh".equals(op))throw problem;
                String pin=a.prefs().getString("pin","");
                Map<String,String> hosts=discover();
                if(!hosts.containsValue(pin))throw problem;
                for(Map.Entry<String,String> entry:hosts.entrySet())if(entry.getValue().equals(pin)){
                    a.prefs().edit().putString("host",entry.getKey()).apply();
                    response=send(a,cmd).put("host",entry.getKey());break;
                }
            }
        }
    }
    catch(Exception e){
        if(BuildConfig.DEBUG)android.util.Log.w("QuotaTest","PC "+e.getClass().getName()+" "+e.getMessage());
        try{response.put("message",e instanceof IllegalArgumentException?e.getMessage():"无法连接电脑。请核对地址、配对状态和网络，先刷新再重试。");}catch(Exception ignored){}
    }
    a.call("pcResult",response);
 }
}
