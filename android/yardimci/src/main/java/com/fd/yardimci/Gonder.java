package com.fd.yardimci;

import android.app.Activity;
import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.app.RemoteInput;
import android.content.Intent;
import android.os.Bundle;

public class Gonder extends Activity {
    @Override protected void onCreate(Bundle b) {
        super.onCreate(b);
        NotificationManager nm = getSystemService(NotificationManager.class);
        nm.createNotificationChannel(new NotificationChannel("m", "Mesajlar", NotificationManager.IMPORTANCE_HIGH));
        String is = getIntent().getStringExtra("is");
        if ("arama".equals(is)) {
            nm.notify(6, new Notification.Builder(this, "m").setSmallIcon(android.R.drawable.sym_action_call).setCategory(Notification.CATEGORY_CALL).setOngoing(true).setContentTitle("Ayşe").setContentText("Gelen arama").build());
            finish(); return;
        }
        if ("bitti".equals(is)) { nm.cancel(6); finish(); return; }
        PendingIntent pi = PendingIntent.getBroadcast(this, 1, new Intent(this, Cevap.class), PendingIntent.FLAG_MUTABLE | PendingIntent.FLAG_UPDATE_CURRENT);
        Notification.Action reply = new Notification.Action.Builder(null, "Cevapla", pi)
            .addRemoteInput(new RemoteInput.Builder("cevap").setLabel("Mesaj").build()).build();
        // WhatsApp gibi: yazi sessiz tek bildirimde, ses grubun ozetinde; "sustur" denince ikisi de sessiz; "ozet" yalniz ozet
        if ("grup".equals(is) || "sustur".equals(is) || "ozet".equals(is)) {
            nm.createNotificationChannel(new NotificationChannel("s", "Sessiz", NotificationManager.IMPORTANCE_LOW));
            int no = "grup".equals(is) ? 20 : "sustur".equals(is) ? 30 : 40;
            String metin = getIntent().getStringExtra("metin"); if (metin == null) metin = "Selam";
            Notification.MessagingStyle st = new Notification.MessagingStyle("Ben").addMessage("Eski mesaj", 1000L, is).addMessage(metin, getIntent().getLongExtra("saat", 2000L), is);
            if (!"ozet".equals(is)) nm.notify(no, new Notification.Builder(this, "s").setSmallIcon(android.R.drawable.sym_action_chat).setContentTitle(is).setContentText("2 yeni mesaj").setStyle(st).setGroup(is).addAction(reply).build());
            nm.notify(no + 1, new Notification.Builder(this, "sustur".equals(is) ? "s" : "m").setSmallIcon(android.R.drawable.sym_action_chat).setContentTitle(is).setContentText(metin).setCategory(Notification.CATEGORY_MESSAGE).setGroup(is).setGroupSummary(true).build());
            finish(); return;
        }
        nm.notify(5, new Notification.Builder(this, "m").setSmallIcon(android.R.drawable.sym_action_chat)
            .setContentTitle("Ayşe").setContentText("Akşam geliyor musun?").addAction(reply).build());
        finish();
    }
}
