package com.mar7thdev.march7thhoney;

import android.content.Context;
import android.content.Intent;
import android.database.Cursor;
import android.database.MatrixCursor;
import android.net.Uri;
import android.os.CancellationSignal;
import android.os.ParcelFileDescriptor;
import android.provider.DocumentsContract;
import android.provider.DocumentsContract.Document;
import android.provider.DocumentsContract.Root;
import android.provider.DocumentsProvider;
import android.webkit.MimeTypeMap;

import java.io.File;
import java.io.FileNotFoundException;
import java.io.IOException;
import java.util.Locale;

/**
 * Lists the server folder in the system file manager, the way to edit Config.json, replace Resource.bin or copy the
 * database. A document ID is the path below that folder; the folder itself is "/".
 */
public final class ServerFilesProvider extends DocumentsProvider {
    private static final String ROOT_ID = "server";
    private static final String ROOT_DOCUMENT = "/";

    private static final String[] ROOT_COLUMNS = {Root.COLUMN_ROOT_ID, Root.COLUMN_DOCUMENT_ID, Root.COLUMN_TITLE,
            Root.COLUMN_ICON, Root.COLUMN_FLAGS, Root.COLUMN_MIME_TYPES};
    private static final String[] DOCUMENT_COLUMNS = {Document.COLUMN_DOCUMENT_ID, Document.COLUMN_DISPLAY_NAME,
            Document.COLUMN_MIME_TYPE, Document.COLUMN_SIZE, Document.COLUMN_LAST_MODIFIED, Document.COLUMN_FLAGS};

    static Intent openIntent(Context context) {
        Uri root = DocumentsContract.buildRootUri(context.getPackageName() + ".files", ROOT_ID);
        return new Intent(Intent.ACTION_VIEW).setDataAndType(root, Root.MIME_TYPE_ITEM);
    }

    @Override
    public boolean onCreate() {
        return true;
    }

    @Override
    public Cursor queryRoots(String[] projection) {
        MatrixCursor cursor = new MatrixCursor(projection != null ? projection : ROOT_COLUMNS);
        cursor.newRow()
                .add(Root.COLUMN_ROOT_ID, ROOT_ID)
                .add(Root.COLUMN_DOCUMENT_ID, ROOT_DOCUMENT)
                .add(Root.COLUMN_TITLE, getContext().getString(R.string.app_name))
                .add(Root.COLUMN_ICON, R.mipmap.ic_launcher)
                .add(Root.COLUMN_FLAGS, Root.FLAG_LOCAL_ONLY | Root.FLAG_SUPPORTS_CREATE
                        | Root.FLAG_SUPPORTS_IS_CHILD)
                .add(Root.COLUMN_MIME_TYPES, "*/*");
        return cursor;
    }

    @Override
    public Cursor queryDocument(String documentId, String[] projection) throws FileNotFoundException {
        MatrixCursor cursor = new MatrixCursor(projection != null ? projection : DOCUMENT_COLUMNS);
        addRow(cursor, file(documentId));
        return cursor;
    }

    @Override
    public Cursor queryChildDocuments(String parentDocumentId, String[] projection, String sortOrder)
            throws FileNotFoundException {
        MatrixCursor cursor = new MatrixCursor(projection != null ? projection : DOCUMENT_COLUMNS);
        File[] children = file(parentDocumentId).listFiles();
        if (children != null) {
            for (File child : children) addRow(cursor, child);
        }
        cursor.setNotificationUri(getContext().getContentResolver(), childrenUri(parentDocumentId));
        return cursor;
    }

    @Override
    public ParcelFileDescriptor openDocument(String documentId, String mode, CancellationSignal signal)
            throws FileNotFoundException {
        return ParcelFileDescriptor.open(file(documentId), ParcelFileDescriptor.parseMode(mode));
    }

    @Override
    public String createDocument(String parentDocumentId, String mimeType, String displayName)
            throws FileNotFoundException {
        File parent = file(parentDocumentId);
        // The caller names the type; a name such as Resource.bin or Config.json must stay as it is.
        File target = child(parent, displayName);
        int dot = displayName.lastIndexOf('.');
        String stem = dot > 0 ? displayName.substring(0, dot) : displayName;
        String extension = dot > 0 ? displayName.substring(dot) : "";
        for (int i = 1; target.exists(); i++) target = child(parent, stem + " (" + i + ")" + extension);

        try {
            boolean created = Document.MIME_TYPE_DIR.equals(mimeType) ? target.mkdir() : target.createNewFile();
            if (!created) throw new FileNotFoundException(target.getPath());
        } catch (IOException e) {
            throw notFound(e);
        }
        notifyChildren(parent);
        return id(target);
    }

    @Override
    public String renameDocument(String documentId, String displayName) throws FileNotFoundException {
        File source = file(documentId);
        File target = child(source.getParentFile(), displayName);
        if (target.exists() || !source.renameTo(target)) throw new FileNotFoundException(target.getPath());
        notifyChildren(source.getParentFile());
        return id(target);
    }

    @Override
    public void deleteDocument(String documentId) throws FileNotFoundException {
        File file = file(documentId);
        deleteTree(file);
        notifyChildren(file.getParentFile());
    }

    @Override
    public boolean isChildDocument(String parentDocumentId, String documentId) {
        return ROOT_DOCUMENT.equals(parentDocumentId) || documentId.startsWith(parentDocumentId + "/");
    }

    private static void deleteTree(File file) throws FileNotFoundException {
        File[] children = file.listFiles();
        if (children != null) {
            for (File child : children) deleteTree(child);
        }
        if (!file.delete()) throw new FileNotFoundException(file.getPath());
    }

    private void addRow(MatrixCursor cursor, File file) throws FileNotFoundException {
        String documentId = id(file);
        boolean isRoot = documentId.equals(ROOT_DOCUMENT);
        boolean isDirectory = file.isDirectory();
        int flags = isDirectory ? Document.FLAG_DIR_SUPPORTS_CREATE : Document.FLAG_SUPPORTS_WRITE;
        if (!isRoot) flags |= Document.FLAG_SUPPORTS_DELETE | Document.FLAG_SUPPORTS_RENAME;
        cursor.newRow()
                .add(Document.COLUMN_DOCUMENT_ID, documentId)
                .add(Document.COLUMN_DISPLAY_NAME, isRoot ? getContext().getString(R.string.app_name) : file.getName())
                .add(Document.COLUMN_MIME_TYPE, isDirectory ? Document.MIME_TYPE_DIR : mimeType(file.getName()))
                .add(Document.COLUMN_SIZE, isDirectory ? null : file.length())
                .add(Document.COLUMN_LAST_MODIFIED, file.lastModified())
                .add(Document.COLUMN_FLAGS, flags);
    }

    private static String mimeType(String name) {
        String extension = name.substring(name.lastIndexOf('.') + 1).toLowerCase(Locale.ROOT);
        // Text editors open files by this type, and not every system knows the extensions.
        if (extension.equals("json") || extension.equals("log") || extension.equals("pem")) return "text/plain";
        String type = MimeTypeMap.getSingleton().getMimeTypeFromExtension(extension);
        return type != null ? type : "application/octet-stream";
    }

    private File root() throws FileNotFoundException {
        File server = new ServerPaths(getContext()).server;
        // The folder is there before the first start, so Config.json can be put in place beforehand.
        if (!server.isDirectory() && !server.mkdirs()) throw new FileNotFoundException(server.getPath());
        try {
            return server.getCanonicalFile();
        } catch (IOException e) {
            throw notFound(e);
        }
    }

    private File file(String documentId) throws FileNotFoundException {
        File root = root();
        File file;
        try {
            file = new File(root, documentId).getCanonicalFile();
        } catch (IOException e) {
            throw notFound(e);
        }
        if (!file.equals(root) && !file.getPath().startsWith(root.getPath() + "/")) {
            throw new FileNotFoundException(documentId);
        }
        if (!file.exists()) throw new FileNotFoundException(documentId);
        return file;
    }

    private static File child(File parent, String name) throws FileNotFoundException {
        if (name.isEmpty() || name.equals(".") || name.equals("..") || name.indexOf('/') >= 0) {
            throw new FileNotFoundException(name);
        }
        return new File(parent, name);
    }

    private String id(File file) throws FileNotFoundException {
        String relative = file.getPath().substring(root().getPath().length());
        return relative.isEmpty() ? ROOT_DOCUMENT : relative;
    }

    private Uri childrenUri(String documentId) {
        return DocumentsContract.buildChildDocumentsUri(getContext().getPackageName() + ".files", documentId);
    }

    private void notifyChildren(File parent) throws FileNotFoundException {
        getContext().getContentResolver().notifyChange(childrenUri(id(parent)), null);
    }

    private static FileNotFoundException notFound(IOException cause) {
        FileNotFoundException exception = new FileNotFoundException(cause.getMessage());
        exception.initCause(cause);
        return exception;
    }
}
