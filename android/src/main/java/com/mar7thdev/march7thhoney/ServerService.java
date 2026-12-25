package com.mar7thdev.march7thhoney;

import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.app.Service;
import android.content.Context;
import android.content.Intent;
import android.content.pm.ServiceInfo;
import android.os.Build;
import android.os.Handler;
import android.os.IBinder;
import android.os.Looper;
import android.os.PowerManager;
import android.os.Process;

import com.mar7thdev.march7thhoney.ServerMonitor.State;

import java.io.BufferedReader;
import java.io.File;
import java.io.IOException;
import java.io.InputStreamReader;
import java.io.OutputStream;
import java.net.InetSocketAddress;
import java.net.Socket;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.util.Locale;
import java.util.Map;
import java.util.TimeZone;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.regex.Pattern;

/** Runs the server as a child process and keeps it alive while the app is in the background. */
public final class ServerService extends Service {
    static final String ACTION_START = "start";
    static final String ACTION_STOP = "stop";
    static final String ACTION_FORCE_STOP = "force_stop";
    static final String ACTION_COMMAND = "command";
    static final String EXTRA_COMMAND = "command";

    private static final String CHANNEL = "server";
    private static final int NOTIFICATION_ID = 1;
    private static final int SIGTERM = 15;
    private static final int READY_POLL_MS = 500;
    private static final Pattern ANSI = Pattern.compile("\u001b\\[[0-9;?]*[A-Za-z]");

    private final ServerMonitor monitor = ServerMonitor.INSTANCE;
    private final Handler main = new Handler(Looper.getMainLooper());
    private final ExecutorService commands = Executors.newSingleThreadExecutor();

    // Main thread only.
    private Thread worker;
    private PowerManager.WakeLock wakeLock;

    // Set by the worker while the process exists.
    private volatile java.lang.Process process;
    private volatile int pid;
    private volatile boolean stopRequested;

    static void send(Context context, String action) {
        Intent intent = new Intent(context, ServerService.class).setAction(action);
        if (action.equals(ACTION_START)) context.startForegroundService(intent);
        else context.startService(intent);
    }

    static void sendCommand(Context context, String command) {
        context.startService(new Intent(context, ServerService.class)
                .setAction(ACTION_COMMAND).putExtra(EXTRA_COMMAND, command));
    }

    @Override
    public IBinder onBind(Intent intent) {
        return null;
    }

    @Override
    public void onCreate() {
        super.onCreate();
        NotificationChannel channel = new NotificationChannel(CHANNEL, getString(R.string.channel_name),
                NotificationManager.IMPORTANCE_LOW);
        getSystemService(NotificationManager.class).createNotificationChannel(channel);
    }

    @Override
    public int onStartCommand(Intent intent, int flags, int startId) {
        String action = intent == null ? null : intent.getAction();
        if (ACTION_START.equals(action)) start();
        else if (ACTION_STOP.equals(action)) stop(false);
        else if (ACTION_FORCE_STOP.equals(action)) stop(true);
        else if (ACTION_COMMAND.equals(action)) writeCommand(intent.getStringExtra(EXTRA_COMMAND));

        if (worker == null) stopSelf();
        return START_NOT_STICKY;
    }

    @Override
    public void onDestroy() {
        // The system can end the service without onStartCommand; the server must not outlive it.
        java.lang.Process running = process;
        if (running != null) running.destroy();
        commands.shutdown();
        super.onDestroy();
    }

    private void start() {
        if (worker == null) monitor.setState(State.STARTING);
        // Also when it is running already: startForegroundService obliges the service to answer every time.
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.UPSIDE_DOWN_CAKE) {
            startForeground(NOTIFICATION_ID, notification(), ServiceInfo.FOREGROUND_SERVICE_TYPE_SPECIAL_USE);
        } else {
            startForeground(NOTIFICATION_ID, notification());
        }
        if (worker != null) return;

        // Without it the server stops answering other devices once the screen is off.
        wakeLock = getSystemService(PowerManager.class)
                .newWakeLock(PowerManager.PARTIAL_WAKE_LOCK, "March7thHoney:server");
        wakeLock.acquire();

        stopRequested = false;
        worker = new Thread(this::run, "server");
        worker.start();
    }

    /** Asks the server to save and exit, or ends it at once without saving. */
    private void stop(boolean force) {
        if (worker == null) return;
        stopRequested = true;
        setState(State.STOPPING);

        java.lang.Process running = process;
        if (running == null) return;
        if (force) running.destroyForcibly();
        else if (pid > 0) Process.sendSignal(pid, SIGTERM);
    }

    private void writeCommand(String command) {
        java.lang.Process running = process;
        if (running == null || command == null) return;
        monitor.log("> " + command);
        // The pipe can be full while the server is busy.
        commands.execute(() -> {
            try {
                OutputStream input = running.getOutputStream();
                input.write((command + "\n").getBytes(StandardCharsets.UTF_8));
                input.flush();
            } catch (IOException e) {
                monitor.log(e.toString());
            }
        });
    }

    private void run() {
        try {
            if (Payload.isOutdated(this)) {
                setState(State.UNPACKING);
                monitor.log(getString(R.string.log_unpacking));
                Payload.install(this);
            }
            if (!stopRequested) {
                setState(State.STARTING);
                int exitCode = runProcess();
                monitor.log(getString(R.string.log_exited, exitCode));
            }
        } catch (Exception e) {
            monitor.log(getString(R.string.log_failed, e.toString()));
        } finally {
            process = null;
            pid = 0;
            main.post(this::finish);
        }
    }

    private void finish() {
        worker = null;
        wakeLock.release();
        monitor.setState(State.STOPPED);
        stopForeground(STOP_FOREGROUND_REMOVE);
        stopSelf();
    }

    private int runProcess() throws IOException, InterruptedException {
        ServerPaths paths = new ServerPaths(this);
        java.lang.Process started = processBuilder(paths).start();
        process = started;

        try (BufferedReader output = new BufferedReader(
                new InputStreamReader(started.getInputStream(), StandardCharsets.UTF_8))) {
            // The launcher's first line; see launcher.c.
            String first = output.readLine();
            if (first != null && first.matches("\\d+")) pid = Integer.parseInt(first);
            else if (first != null) monitor.log(first);
            // Stop was pressed before there was a process to signal.
            if (stopRequested) started.destroy();

            Thread ready = new Thread(() -> awaitReady(paths, started), "server-ready");
            ready.start();

            for (String line = output.readLine(); line != null; line = output.readLine()) {
                String text = ANSI.matcher(line).replaceAll("");
                if (!text.trim().isEmpty()) monitor.log(text);
            }
        }
        return started.waitFor();
    }

    private ProcessBuilder processBuilder(ServerPaths paths) throws IOException {
        Files.createDirectories(paths.server.toPath());
        ProcessBuilder builder = new ProcessBuilder(
                new File(getApplicationInfo().nativeLibraryDir, "libmarch7th.so").getPath(),
                new File(paths.dotnet, "libhostfxr.so").getPath(),
                paths.dotnet.getPath(),
                new File(paths.app, "March7thHoney.dll").getPath());
        builder.directory(paths.server);
        builder.redirectErrorStream(true);

        Map<String, String> env = builder.environment();
        env.put("HOME", paths.server.getPath());
        env.put("TMPDIR", getCacheDir().getPath());
        Locale locale = Locale.getDefault();
        env.put("LANG", locale.getLanguage() + "_" + locale.getCountry() + ".UTF-8");
        env.put("TZ", TimeZone.getDefault().getID());
        env.put("TZDIR", paths.zoneInfo.getPath());
        // OpenSSL; the runtime finds its other libraries by itself.
        env.put("LD_LIBRARY_PATH", new File(paths.dotnet, "lib").getPath());
        // Selects libssl.so.3 from there. The runtime would otherwise open the system's libssl.so, which is BoringSSL and
        // lacks functions that .NET needs.
        env.put("DOTNET_OPENSSL_VERSION_OVERRIDE", "3");
        // Android 14 moved the certificates that updates maintain.
        File certificates = new File("/apex/com.android.conscrypt/cacerts");
        env.put("SSL_CERT_DIR", certificates.isDirectory() ? certificates.getPath() : "/system/etc/security/cacerts");

        // The server targets .NET 10, whose CoreCLR does not support this platform; the bundled runtime is newer.
        env.put("DOTNET_ROLL_FORWARD", "Major");
        // Apps cannot use the system's ICU library.
        env.put("DOTNET_SYSTEM_GLOBALIZATION_INVARIANT", "1");
        env.put("DOTNET_SYSTEM_GLOBALIZATION_PREDEFINED_CULTURES_ONLY", "0");
        // 64 GB (hexadecimal). The default of 256 GB can fail where user space has only 39 address bits.
        env.put("DOTNET_GCRegionRange", "1000000000");
        env.put("DOTNET_EnableDiagnostics", "0");
        env.put("DOTNET_EnableWriteXorExecute", "0");
        return builder;
    }

    /** The server opens its web port last, so the first accepted connection means that it is ready. */
    private void awaitReady(ServerPaths paths, java.lang.Process started) {
        while (started.isAlive() && !stopRequested) {
            ServerPaths.WebAddress address = paths.readWebAddress();
            try (Socket socket = new Socket()) {
                socket.connect(new InetSocketAddress(address.host, address.port), READY_POLL_MS);
                setState(State.RUNNING);
                return;
            } catch (IOException e) {
                try {
                    Thread.sleep(READY_POLL_MS);
                } catch (InterruptedException interrupted) {
                    return;
                }
            }
        }
    }

    private void setState(State state) {
        main.post(() -> {
            // A state reported by the worker can arrive after the user asked to stop or after the process ended.
            if (worker == null || (stopRequested && state != State.STOPPING)) return;
            monitor.setState(state);
            getSystemService(NotificationManager.class).notify(NOTIFICATION_ID, notification());
        });
    }

    private Notification notification() {
        PendingIntent open = PendingIntent.getActivity(this, 0, new Intent(this, MainActivity.class),
                PendingIntent.FLAG_IMMUTABLE);
        PendingIntent stop = PendingIntent.getService(this, 0,
                new Intent(this, ServerService.class).setAction(ACTION_STOP), PendingIntent.FLAG_IMMUTABLE);
        Notification.Builder builder = new Notification.Builder(this, CHANNEL)
                .setSmallIcon(R.drawable.ic_server)
                .setContentTitle(getString(R.string.app_name))
                .setContentText(getString(MainActivity.label(monitor.state())))
                .setContentIntent(open)
                .setOngoing(true)
                .setOnlyAlertOnce(true);
        if (monitor.state() != State.STOPPING) {
            builder.addAction(new Notification.Action.Builder(null, getString(R.string.stop), stop).build());
        }
        return builder.build();
    }
}
