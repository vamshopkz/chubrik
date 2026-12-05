package kz.chubrik.gallery;

import android.app.Activity;
import android.app.Fragment;
import android.content.ContentResolver;
import android.content.ContentValues;
import android.content.Intent;
import android.graphics.Bitmap;
import android.graphics.BitmapFactory;
import android.graphics.Matrix;
import android.media.ExifInterface;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.os.Environment;
import android.provider.MediaStore;

import com.unity3d.player.UnityPlayer;

import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.InputStream;
import java.io.OutputStream;

/** 04.12 «Подхат»: pick a picture from the phone's gallery, and save Chubrik photos into the gallery. */
public class ChubrikGallery {

    /** Opens the phone's picture picker; the chosen picture (made smaller) is written to outPath, then
     *  UnitySendMessage(go, method, outPath) — or "" if nothing was chosen. */
    public static void pick(final Activity act, final String go, final String method, final String outPath) {
        act.runOnUiThread(new Runnable() {
            public void run() {
                try {
                    PickFragment f = new PickFragment();
                    Bundle b = new Bundle();
                    b.putString("go", go); b.putString("method", method); b.putString("out", outPath);
                    f.setArguments(b);
                    act.getFragmentManager().beginTransaction().add(f, "chubrik_pick").commitAllowingStateLoss();
                } catch (Throwable e) {
                    UnityPlayer.UnitySendMessage(go, method, "");
                }
            }
        });
    }

    public static class PickFragment extends Fragment {
        boolean started;

        @Override
        public void onCreate(Bundle state) {
            super.onCreate(state);
            if (started) return;
            started = true;
            try {
                Intent i = new Intent(Intent.ACTION_GET_CONTENT);
                i.setType("image/*");
                i.addCategory(Intent.CATEGORY_OPENABLE);
                startActivityForResult(i, 7771);
            } catch (Throwable e) {
                done("");
            }
        }

        @Override
        public void onActivityResult(int req, int res, Intent data) {
            String result = "";
            if (req == 7771 && res == Activity.RESULT_OK && data != null && data.getData() != null) {
                try {
                    result = copy(getActivity().getContentResolver(), data.getData(), getArguments().getString("out"));
                } catch (Throwable e) {
                    result = "";
                }
            }
            done(result);
        }

        void done(String result) {
            Bundle b = getArguments();
            UnityPlayer.UnitySendMessage(b.getString("go"), b.getString("method"), result);
            try { getFragmentManager().beginTransaction().remove(this).commitAllowingStateLoss(); } catch (Throwable e) { }
        }
    }

    static String copy(ContentResolver cr, Uri uri, String out) throws Exception {
        BitmapFactory.Options o = new BitmapFactory.Options();
        o.inJustDecodeBounds = true;
        InputStream in = cr.openInputStream(uri);
        BitmapFactory.decodeStream(in, null, o);
        in.close();
        int sample = 1;
        while (o.outWidth / (sample * 2) >= 1024 && o.outHeight / (sample * 2) >= 1024) sample *= 2;
        BitmapFactory.Options o2 = new BitmapFactory.Options();
        o2.inSampleSize = sample;
        in = cr.openInputStream(uri);
        Bitmap bmp = BitmapFactory.decodeStream(in, null, o2);
        in.close();
        if (bmp == null) return "";
        int rot = 0;
        try {
            in = cr.openInputStream(uri);
            ExifInterface ex = new ExifInterface(in);
            int or = ex.getAttributeInt(ExifInterface.TAG_ORIENTATION, ExifInterface.ORIENTATION_NORMAL);
            in.close();
            if (or == ExifInterface.ORIENTATION_ROTATE_90) rot = 90;
            else if (or == ExifInterface.ORIENTATION_ROTATE_180) rot = 180;
            else if (or == ExifInterface.ORIENTATION_ROTATE_270) rot = 270;
        } catch (Throwable e) { }
        if (rot != 0) {
            Matrix m = new Matrix();
            m.postRotate(rot);
            bmp = Bitmap.createBitmap(bmp, 0, 0, bmp.getWidth(), bmp.getHeight(), m, true);
        }
        FileOutputStream fo = new FileOutputStream(out);
        bmp.compress(Bitmap.CompressFormat.JPEG, 88, fo);
        fo.close();
        return out;
    }

    /** Puts a photo (a JPG file) into the phone's gallery, album «Chubrik». */
    public static boolean saveToGallery(Activity act, String path, String name) {
        try {
            ContentResolver cr = act.getContentResolver();
            if (Build.VERSION.SDK_INT >= 29) {
                ContentValues v = new ContentValues();
                v.put(MediaStore.Images.Media.DISPLAY_NAME, name);
                v.put(MediaStore.Images.Media.MIME_TYPE, "image/jpeg");
                v.put(MediaStore.Images.Media.RELATIVE_PATH, Environment.DIRECTORY_PICTURES + "/Chubrik");
                v.put(MediaStore.Images.Media.IS_PENDING, 1);
                Uri uri = cr.insert(MediaStore.Images.Media.EXTERNAL_CONTENT_URI, v);
                if (uri == null) return false;
                OutputStream os = cr.openOutputStream(uri);
                FileInputStream fi = new FileInputStream(new File(path));
                byte[] buf = new byte[65536];
                int n;
                while ((n = fi.read(buf)) > 0) os.write(buf, 0, n);
                fi.close();
                os.close();
                v.clear();
                v.put(MediaStore.Images.Media.IS_PENDING, 0);
                cr.update(uri, v, null, null);
                return true;
            }
            return MediaStore.Images.Media.insertImage(cr, path, name, "Chubrik") != null;
        } catch (Throwable e) {
            return false;
        }
    }
}
