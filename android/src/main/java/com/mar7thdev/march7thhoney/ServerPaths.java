package com.mar7thdev.march7thhoney;

import android.content.Context;

import org.json.JSONException;
import org.json.JSONObject;

import java.io.File;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;

/** Where the unpacked runtime, the program and the server's own files live. */
final class ServerPaths {
    final File root;
    /** The .NET runtime; replaced as a whole by an app update. */
    final File dotnet;
    /** The server's assemblies; replaced as a whole by an app update. */
    final File app;
    /** Time zone data in the layout .NET reads on Linux. */
    final File zoneInfo;
    /** The server's working directory: Config.json, Config/ and the database. */
    final File server;

    ServerPaths(Context context) {
        root = context.getFilesDir();
        dotnet = new File(root, "dotnet");
        app = new File(root, "app");
        zoneInfo = new File(root, "zoneinfo");
        server = new File(root, "server");
    }

    /** The address the web server listens on, as this device reaches it. */
    static final class WebAddress {
        final boolean ssl;
        final String host;
        final int port;

        private WebAddress(boolean ssl, String host, int port) {
            this.ssl = ssl;
            this.host = host;
            this.port = port;
        }

        String url(String path) {
            return (ssl ? "https" : "http") + "://" + host + ":" + port + path;
        }
    }

    /** Reads the address from Config.json; before the first start creates that file, the server's defaults apply. */
    WebAddress readWebAddress() {
        JSONObject http = null;
        try {
            byte[] json = Files.readAllBytes(new File(server, "Config.json").toPath());
            // A file edited on Windows may start with a byte order mark, which JSONObject skips.
            http = new JSONObject(new String(json, StandardCharsets.UTF_8)).optJSONObject("HttpServer");
        } catch (IOException | JSONException ignored) {
            // Not created yet, or the server is writing it right now.
        }
        if (http == null) http = new JSONObject();

        String bind = http.optString("BindAddress", "0.0.0.0");
        boolean everyInterface = bind.isEmpty() || bind.equals("0.0.0.0");
        return new WebAddress(http.optBoolean("UseSSL", false), everyInterface ? "127.0.0.1" : bind,
                http.optInt("Port", 21000));
    }
}
