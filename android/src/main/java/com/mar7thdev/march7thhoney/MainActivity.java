package com.mar7thdev.march7thhoney;

import android.Manifest;
import android.app.Activity;
import android.content.ActivityNotFoundException;
import android.content.ClipData;
import android.content.ClipboardManager;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.content.res.ColorStateList;
import android.graphics.Insets;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.view.View;
import android.view.ViewGroup;
import android.view.WindowInsets;
import android.view.inputmethod.EditorInfo;
import android.widget.ArrayAdapter;
import android.widget.Button;
import android.widget.EditText;
import android.widget.ListView;
import android.widget.TextView;
import android.widget.Toast;

import com.mar7thdev.march7thhoney.ServerMonitor.State;

/** Starts and stops the server, shows its console and sends commands to it. */
public final class MainActivity extends Activity implements ServerMonitor.Listener {
    private final ServerMonitor monitor = ServerMonitor.INSTANCE;

    private TextView status;
    private Button toggle;
    private View admin;
    private EditText command;
    private View send;
    private ArrayAdapter<String> log;

    static int label(State state) {
        switch (state) {
            case UNPACKING:
                return R.string.state_unpacking;
            case STARTING:
                return R.string.state_starting;
            case RUNNING:
                return R.string.state_running;
            case STOPPING:
                return R.string.state_stopping;
            default:
                return R.string.state_stopped;
        }
    }

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        setContentView(R.layout.activity_main);
        findViewById(R.id.root).setOnApplyWindowInsetsListener(MainActivity::applyInsets);

        status = findViewById(R.id.status);
        toggle = findViewById(R.id.toggle);
        admin = findViewById(R.id.admin);
        command = findViewById(R.id.command);
        send = findViewById(R.id.send);

        toggle.setOnClickListener(view -> toggle());
        admin.setOnClickListener(view -> open(new Intent(Intent.ACTION_VIEW,
                Uri.parse(new ServerPaths(this).readWebAddress().url("/admin")))));
        findViewById(R.id.files).setOnClickListener(view -> open(ServerFilesProvider.openIntent(this)));
        send.setOnClickListener(view -> sendCommand());
        command.setOnEditorActionListener((view, action, event) -> {
            if (action != EditorInfo.IME_ACTION_SEND) return false;
            sendCommand();
            return true;
        });

        log = new LogAdapter();
        ListView list = findViewById(R.id.log);
        list.setAdapter(log);
        list.setEmptyView(findViewById(R.id.log_empty));
        list.setOnItemLongClickListener((parent, view, position, id) -> {
            getSystemService(ClipboardManager.class)
                    .setPrimaryClip(ClipData.newPlainText(getString(R.string.app_name), log.getItem(position)));
            Toast.makeText(this, R.string.copied, Toast.LENGTH_SHORT).show();
            return true;
        });
    }

    @Override
    protected void onStart() {
        super.onStart();
        monitor.setListener(this);
        onServerChanged();
    }

    @Override
    protected void onStop() {
        monitor.setListener(null);
        super.onStop();
    }

    @Override
    public void onServerChanged() {
        State state = monitor.state();
        status.setText(label(state));
        status.setCompoundDrawableTintList(ColorStateList.valueOf(getColor(
                state == State.RUNNING ? R.color.running : state == State.STOPPED ? R.color.muted : R.color.busy)));
        toggle.setText(state == State.STOPPED ? R.string.start
                : state == State.STOPPING ? R.string.force_stop : R.string.stop);
        admin.setEnabled(state == State.RUNNING);
        command.setEnabled(state == State.RUNNING);
        send.setEnabled(state == State.RUNNING);
        log.notifyDataSetChanged();
    }

    private void toggle() {
        if (monitor.state() == State.STOPPING) {
            ServerService.send(this, ServerService.ACTION_FORCE_STOP);
            return;
        }
        if (monitor.state() != State.STOPPED) {
            ServerService.send(this, ServerService.ACTION_STOP);
            return;
        }
        // The server runs either way; without the permission its notification is just not shown.
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU
                && checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED) {
            requestPermissions(new String[]{Manifest.permission.POST_NOTIFICATIONS}, 0);
        }
        ServerService.send(this, ServerService.ACTION_START);
    }

    private void sendCommand() {
        String text = command.getText().toString().trim();
        if (text.isEmpty()) return;
        ServerService.sendCommand(this, text);
        command.setText("");
    }

    private void open(Intent intent) {
        try {
            startActivity(intent);
        } catch (ActivityNotFoundException e) {
            Toast.makeText(this, R.string.no_app, Toast.LENGTH_LONG).show();
        }
    }

    /** Android 15 draws the app behind the system bars and leaves the keyboard to it as well. */
    private static WindowInsets applyInsets(View view, WindowInsets insets) {
        Insets edges = Build.VERSION.SDK_INT >= Build.VERSION_CODES.R
                ? insets.getInsets(WindowInsets.Type.systemBars() | WindowInsets.Type.displayCutout()
                | WindowInsets.Type.ime())
                : insets.getSystemWindowInsets();
        view.setPadding(edges.left, edges.top, edges.right, edges.bottom);
        return insets;
    }

    private final class LogAdapter extends ArrayAdapter<String> {
        LogAdapter() {
            super(MainActivity.this, R.layout.log_line, monitor.lines());
        }

        @Override
        public View getView(int position, View convertView, ViewGroup parent) {
            TextView view = (TextView) super.getView(position, convertView, parent);
            view.setTextColor(getColor(color(getItem(position))));
            return view;
        }

        /** The server writes "[time] [module] LEVEL message". */
        private int color(String line) {
            if (line.startsWith("> ")) return R.color.log_command;
            if (line.contains("] ERROR ") || line.contains("] FATAL ")) return R.color.log_error;
            if (line.contains("] WARN ")) return R.color.log_warning;
            return R.color.log_text;
        }
    }
}
