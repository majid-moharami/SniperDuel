package com.moharami.sniperduel;

import android.app.Activity;
import android.content.Intent;
import android.graphics.Bitmap;
import android.graphics.BitmapFactory;
import android.graphics.Matrix;
import android.media.ExifInterface;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import com.unity3d.player.UnityPlayer;
import java.io.File;
import java.io.FileOutputStream;
import java.io.InputStream;

/**
 * Opens the system photo picker, crops the chosen picture to a square and saves it for the game.
 * The picker hands over exactly one picture, so the app needs no permission to read the gallery.
 */
public final class PhotoPickActivity extends Activity {
    private static final int REQUEST = 71;

    public static void open(Activity from, String path, int size, String listener) {
        Intent i = new Intent(from, PhotoPickActivity.class);
        i.putExtra("path", path);
        i.putExtra("size", size);
        i.putExtra("listener", listener);
        from.startActivity(i);
    }

    @Override
    protected void onCreate(Bundle state) {
        super.onCreate(state);
        if (state != null) return; // recreated while the picker is open
        try {
            Intent pick = Build.VERSION.SDK_INT >= 33
                ? new Intent("android.provider.action.PICK_IMAGES")
                : new Intent(Intent.ACTION_GET_CONTENT).addCategory(Intent.CATEGORY_OPENABLE);
            pick.setType("image/*");
            startActivityForResult(pick, REQUEST);
        } catch (Exception e) {
            finishWith("no picker: " + e.getMessage());
        }
    }

    @Override
    protected void onActivityResult(int request, int result, Intent data) {
        super.onActivityResult(request, result, data);
        if (request != REQUEST) return;
        final Uri uri = data != null ? data.getData() : null;
        if (result != RESULT_OK || uri == null) { finishWith("cancel"); return; }
        new Thread(new Runnable() {
            @Override public void run() {
                String answer;
                try { save(uri); answer = "ok"; }
                catch (Throwable e) { answer = "error: " + e; }
                final String done = answer;
                runOnUiThread(new Runnable() { @Override public void run() { finishWith(done); } });
            }
        }).start();
    }

    private void save(Uri uri) throws Exception {
        int size = getIntent().getIntExtra("size", 512);
        BitmapFactory.Options o = new BitmapFactory.Options();
        o.inJustDecodeBounds = true;
        try (InputStream in = getContentResolver().openInputStream(uri)) { BitmapFactory.decodeStream(in, null, o); }
        int shortSide = Math.min(o.outWidth, o.outHeight);
        if (shortSide <= 0) throw new IllegalStateException("not a picture");
        o.inJustDecodeBounds = false;
        o.inSampleSize = 1;
        while (shortSide / (o.inSampleSize * 2) >= size) o.inSampleSize *= 2;
        Bitmap b;
        try (InputStream in = getContentResolver().openInputStream(uri)) { b = BitmapFactory.decodeStream(in, null, o); }
        if (b == null) throw new IllegalStateException("could not decode");

        int turn = 0;
        try (InputStream in = getContentResolver().openInputStream(uri)) {
            switch (new ExifInterface(in).getAttributeInt(ExifInterface.TAG_ORIENTATION, ExifInterface.ORIENTATION_NORMAL)) {
                case ExifInterface.ORIENTATION_ROTATE_90: turn = 90; break;
                case ExifInterface.ORIENTATION_ROTATE_180: turn = 180; break;
                case ExifInterface.ORIENTATION_ROTATE_270: turn = 270; break;
                default: break;
            }
        } catch (Exception ignored) { /* no orientation stored */ }

        int side = Math.min(b.getWidth(), b.getHeight());
        Matrix m = new Matrix();
        m.postScale(size / (float) side, size / (float) side);
        m.postRotate(turn);
        Bitmap square = Bitmap.createBitmap(b, (b.getWidth() - side) / 2, (b.getHeight() - side) / 2, side, side, m, true);
        File target = new File(getIntent().getStringExtra("path")), part = new File(target.getPath() + ".tmp");
        try (FileOutputStream out = new FileOutputStream(part)) { square.compress(Bitmap.CompressFormat.JPEG, 90, out); }
        if (!part.renameTo(target)) throw new IllegalStateException("could not save");
    }

    private void finishWith(String result) {
        UnityPlayer.UnitySendMessage(getIntent().getStringExtra("listener"), "OnPhoto", result);
        finish();
        overridePendingTransition(0, 0);
    }
}
