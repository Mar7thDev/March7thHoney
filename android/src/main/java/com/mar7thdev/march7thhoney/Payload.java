package com.mar7thdev.march7thhoney;

import android.content.Context;
import android.content.pm.PackageManager;

import java.io.BufferedInputStream;
import java.io.File;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.OutputStream;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.util.zip.ZipEntry;
import java.util.zip.ZipInputStream;

/** Unpacks the runtime and the server that the APK carries. */
final class Payload {
    private static final String ARCHIVE = "payload.zip";
    private static final String MARKER = "payload.version";

    private Payload() {
    }

    /** Whether this installation of the app has not been unpacked yet. */
    static boolean isOutdated(Context context) throws IOException {
        File marker = new File(context.getFilesDir(), MARKER);
        return !marker.isFile() || !new String(Files.readAllBytes(marker.toPath()), StandardCharsets.UTF_8)
                .equals(currentVersion(context));
    }

    /**
     * Replaces the runtime and the program, and unpacks the configuration defaults over the server folder. Files the
     * archive does not contain, such as Config.json and Config/Database/, stay as they are.
     */
    static void install(Context context) throws IOException {
        ServerPaths paths = new ServerPaths(context);
        File marker = new File(paths.root, MARKER);
        // Written again only after everything is in place, so an interrupted run starts over.
        Files.deleteIfExists(marker.toPath());
        delete(paths.dotnet);
        delete(paths.app);
        delete(paths.zoneInfo);

        byte[] buffer = new byte[1 << 16];
        try (InputStream asset = context.getAssets().open(ARCHIVE);
             ZipInputStream zip = new ZipInputStream(new BufferedInputStream(asset, 1 << 16))) {
            for (ZipEntry entry = zip.getNextEntry(); entry != null; entry = zip.getNextEntry()) {
                File target = new File(paths.root, entry.getName());
                if (entry.isDirectory()) {
                    Files.createDirectories(target.toPath());
                    continue;
                }
                Files.createDirectories(target.getParentFile().toPath());
                try (OutputStream out = new FileOutputStream(target)) {
                    for (int read = zip.read(buffer); read > 0; read = zip.read(buffer)) {
                        out.write(buffer, 0, read);
                    }
                }
            }
        }

        Files.write(marker.toPath(), currentVersion(context).getBytes(StandardCharsets.UTF_8));
    }

    /** Changes with every installation, also when a rebuilt APK keeps its version number. */
    private static String currentVersion(Context context) {
        try {
            return Long.toString(context.getPackageManager()
                    .getPackageInfo(context.getPackageName(), 0).lastUpdateTime);
        } catch (PackageManager.NameNotFoundException e) {
            throw new IllegalStateException(e);
        }
    }

    private static void delete(File file) throws IOException {
        File[] children = file.listFiles();
        if (children != null) {
            for (File child : children) delete(child);
        }
        Files.deleteIfExists(file.toPath());
    }
}
