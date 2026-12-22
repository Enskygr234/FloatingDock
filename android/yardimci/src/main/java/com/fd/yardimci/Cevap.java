package com.fd.yardimci;

import android.app.RemoteInput;
import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.os.Bundle;
import android.util.Log;

public class Cevap extends BroadcastReceiver {
    @Override public void onReceive(Context c, Intent i) {
        Bundle r = RemoteInput.getResultsFromIntent(i);
        Log.i("YARDIMCI", "CEVAP " + (r == null ? "yok" : r.getCharSequence("cevap")));
    }
}
