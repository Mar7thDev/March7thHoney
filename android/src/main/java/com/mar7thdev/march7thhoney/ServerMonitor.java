package com.mar7thdev.march7thhoney;

import android.os.Handler;
import android.os.Looper;

import java.util.ArrayList;
import java.util.List;

/**
 * The server's state and console output, shared by the service that runs it and the screen that shows it. Everything
 * except {@link #log} belongs to the main thread.
 */
final class ServerMonitor {
    enum State {STOPPED, UNPACKING, STARTING, RUNNING, STOPPING}

    interface Listener {
        void onServerChanged();
    }

    static final ServerMonitor INSTANCE = new ServerMonitor();

    private static final int MAX_LINES = 5000;

    private final Handler main = new Handler(Looper.getMainLooper());
    private final List<String> lines = new ArrayList<>();
    private final List<String> pending = new ArrayList<>();
    private State state = State.STOPPED;
    private Listener listener;

    private ServerMonitor() {
    }

    State state() {
        return state;
    }

    /** The console output; the list is live and keeps its identity. */
    List<String> lines() {
        return lines;
    }

    void setListener(Listener listener) {
        this.listener = listener;
    }

    void setState(State state) {
        this.state = state;
        notifyListener();
    }

    /** Adds a line from any thread. A burst of output reaches the screen as one update. */
    void log(String line) {
        synchronized (pending) {
            pending.add(line);
            if (pending.size() > 1) return;
        }
        main.post(this::flush);
    }

    private void flush() {
        synchronized (pending) {
            lines.addAll(pending);
            pending.clear();
        }
        if (lines.size() > MAX_LINES) lines.subList(0, lines.size() - MAX_LINES).clear();
        notifyListener();
    }

    private void notifyListener() {
        if (listener != null) listener.onServerChanged();
    }
}
