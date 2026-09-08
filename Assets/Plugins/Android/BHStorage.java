package com.vertoker.bullethero;

import android.app.Activity;
import android.app.Fragment;
import android.content.ContentResolver;
import android.content.Context;
import android.content.Intent;
import android.content.UriPermission;
import android.database.Cursor;
import android.net.Uri;
import android.provider.DocumentsContract;

import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.InputStream;
import java.io.OutputStream;
import java.util.List;

/**
 * THE WHOLE ANDROID SIDE OF THE STORAGE ACCESS FRAMEWORK, as the dozen operations this project
 * needs. It mirrors C#'s `ISafNative` one for one; anything added on either side needs the other.
 *
 * <p>EVERY URI THAT CROSSES INTO C# IS A DOCUMENT URI. SAF has two shapes - a tree uri, which
 * `ACTION_OPEN_DOCUMENT_TREE` returns and which can be neither queried nor opened, and a document
 * uri, which can. The picker fragment converts the first into the second the moment it has one, so
 * nothing above ever has to ask which it is holding. Children are still listed through
 * `buildChildDocumentsUriUsingTree`, which works on a document uri that came from a tree because it
 * carries the tree's authority and id with it.</p>
 *
 * <p>THE BYTES ARE COPIED HERE, in `ReadToFile` and `WriteFromFile`, and that is the single most
 * load-bearing decision in this file. A Java `InputStream` cannot become a .NET `Stream` without
 * marshalling every read across JNI; a whole file crossing once costs one call. It is also what
 * hands the C# side a real `FileStream`, which is SEEKABLE - and `LevelPackageReader` requires a
 * seekable stream, which a content provider cannot give.</p>
 *
 * <p>NOTHING HERE THROWS ACROSS JNI. An exception crossing into IL2CPP is a crash rather than an
 * error, so every method answers with a sentinel: an empty string, false, or -1. What went wrong is
 * the caller's to notice, not to catch.</p>
 *
 * <p>Records are separated by U+001E and fields by U+001F. Both are control characters, which
 * `ContentPath` rejects in a store path anyway, so neither can appear in a name this project will
 * go on to use.</p>
 */
public final class BHStorage
{
    public static final String RECORD_SEPARATOR = "\u001E";
    public static final String FIELD_SEPARATOR = "\u001F";

    private static final String MIME_DIRECTORY = DocumentsContract.Document.MIME_TYPE_DIR;

    private BHStorage()
    {
    }

    // ---------------------------------------------------------------- pickers

    public static void PickTree( Context context, String initialUri, BHStorageReceiver receiver )
    {
        Show( context, new BHStoragePickerFragment( receiver,
                BHStoragePickerFragment.MODE_TREE, initialUri, null, null ) );
    }

    public static void PickDocument( Context context, String[] mimeTypes, BHStorageReceiver receiver )
    {
        Show( context, new BHStoragePickerFragment( receiver,
                BHStoragePickerFragment.MODE_OPEN_DOCUMENT, null, mimeTypes, null ) );
    }

    public static void CreateDocument( Context context, String defaultName, String mimeType,
                                       BHStorageReceiver receiver )
    {
        Show( context, new BHStoragePickerFragment( receiver,
                BHStoragePickerFragment.MODE_CREATE_DOCUMENT, null,
                new String[]{ mimeType }, defaultName ) );
    }

    private static void Show( Context context, Fragment fragment )
    {
        ( (Activity) context ).getFragmentManager().beginTransaction()
                .add( 0, fragment ).commitAllowingStateLoss();
    }

    // ----------------------------------------------------------------- grants

    /** name U+001F treeUri, records separated by U+001E. Newest first. */
    public static String ListPersisted( Context context )
    {
        StringBuilder builder = new StringBuilder();
        try
        {
            ContentResolver resolver = context.getContentResolver();
            List<UriPermission> permissions = resolver.getPersistedUriPermissions();
            for( int i = permissions.size() - 1; i >= 0; i-- )
            {
                UriPermission permission = permissions.get( i );
                if( !permission.isReadPermission() )
                    continue;

                Uri tree = permission.getUri();
                Uri document;
                try
                {
                    document = DocumentsContract.buildDocumentUriUsingTree( tree,
                            DocumentsContract.getTreeDocumentId( tree ) );
                }
                catch( Exception e )
                {
                    continue;
                }

                String name = DisplayName( context, document.toString() );
                if( name.length() == 0 )
                    continue; // The folder is gone; a row nobody can act on is worse than no row.

                builder.append( name ).append( FIELD_SEPARATOR )
                        .append( document.toString() ).append( RECORD_SEPARATOR );
            }
        }
        catch( Exception ignored )
        {
        }
        return builder.toString();
    }

    public static void ReleasePersisted( Context context, String uri )
    {
        try
        {
            // The grant lives on the TREE uri, while what travels through C# is the root DOCUMENT
            // uri - releasing the latter silently does nothing, which is a bug that looks exactly
            // like a working button.
            Uri document = Uri.parse( uri );
            Uri tree = DocumentsContract.buildTreeDocumentUri( document.getAuthority(),
                    DocumentsContract.getTreeDocumentId( document ) );

            context.getContentResolver().releasePersistableUriPermission( tree,
                    Intent.FLAG_GRANT_READ_URI_PERMISSION | Intent.FLAG_GRANT_WRITE_URI_PERMISSION );
        }
        catch( Exception ignored )
        {
        }
    }

    // ------------------------------------------------------------------- tree

    public static String DisplayName( Context context, String uri )
    {
        return QueryString( context, uri, DocumentsContract.Document.COLUMN_DISPLAY_NAME );
    }

    public static boolean Exists( Context context, String uri )
    {
        return QueryString( context, uri, DocumentsContract.Document.COLUMN_DOCUMENT_ID ).length() > 0;
    }

    public static boolean IsDirectory( Context context, String uri )
    {
        return MIME_DIRECTORY.equals(
                QueryString( context, uri, DocumentsContract.Document.COLUMN_MIME_TYPE ) );
    }

    public static long Length( Context context, String uri )
    {
        Cursor cursor = null;
        try
        {
            cursor = context.getContentResolver().query( Uri.parse( uri ),
                    new String[]{ DocumentsContract.Document.COLUMN_SIZE }, null, null, null );
            if( cursor != null && cursor.moveToFirst() && !cursor.isNull( 0 ) )
                return cursor.getLong( 0 );
        }
        catch( Exception ignored )
        {
        }
        finally
        {
            Close( cursor );
        }
        return -1L;
    }

    /** name U+001F uri U+001F isDirectory, records separated by U+001E. */
    public static String ListChildren( Context context, String parentUri )
    {
        StringBuilder builder = new StringBuilder();
        Cursor cursor = null;
        try
        {
            Uri parent = Uri.parse( parentUri );
            Uri children = DocumentsContract.buildChildDocumentsUriUsingTree( parent,
                    DocumentsContract.getDocumentId( parent ) );

            cursor = context.getContentResolver().query( children, new String[]{
                    DocumentsContract.Document.COLUMN_DOCUMENT_ID,
                    DocumentsContract.Document.COLUMN_DISPLAY_NAME,
                    DocumentsContract.Document.COLUMN_MIME_TYPE }, null, null, null );

            while( cursor != null && cursor.moveToNext() )
            {
                String documentId = cursor.getString( 0 );
                String name = cursor.getString( 1 );
                String mime = cursor.getString( 2 );
                if( documentId == null || name == null )
                    continue;

                Uri child = DocumentsContract.buildDocumentUriUsingTree( parent, documentId );
                builder.append( name ).append( FIELD_SEPARATOR )
                        .append( child.toString() ).append( FIELD_SEPARATOR )
                        .append( MIME_DIRECTORY.equals( mime ) ? "1" : "0" )
                        .append( RECORD_SEPARATOR );
            }
        }
        catch( Exception ignored )
        {
        }
        finally
        {
            Close( cursor );
        }
        return builder.toString();
    }

    /** The child called {@code name}, or an empty string when there is none. */
    public static String ChildUri( Context context, String parentUri, String name )
    {
        Cursor cursor = null;
        try
        {
            Uri parent = Uri.parse( parentUri );
            Uri children = DocumentsContract.buildChildDocumentsUriUsingTree( parent,
                    DocumentsContract.getDocumentId( parent ) );

            cursor = context.getContentResolver().query( children, new String[]{
                    DocumentsContract.Document.COLUMN_DOCUMENT_ID,
                    DocumentsContract.Document.COLUMN_DISPLAY_NAME }, null, null, null );

            while( cursor != null && cursor.moveToNext() )
            {
                if( !name.equals( cursor.getString( 1 ) ) )
                    continue;

                return DocumentsContract.buildDocumentUriUsingTree( parent,
                        cursor.getString( 0 ) ).toString();
            }
        }
        catch( Exception ignored )
        {
        }
        finally
        {
            Close( cursor );
        }
        return "";
    }

    public static String CreateFile( Context context, String parentUri, String name, String mimeType )
    {
        try
        {
            Uri created = DocumentsContract.createDocument( context.getContentResolver(),
                    Uri.parse( parentUri ), mimeType, name );
            return created == null ? "" : created.toString();
        }
        catch( Exception e )
        {
            return "";
        }
    }

    public static String CreateDirectory( Context context, String parentUri, String name )
    {
        return CreateFile( context, parentUri, name, MIME_DIRECTORY );
    }

    public static void Delete( Context context, String uri )
    {
        try
        {
            DocumentsContract.deleteDocument( context.getContentResolver(), Uri.parse( uri ) );
        }
        catch( Exception ignored )
        {
        }
    }

    // -------------------------------------------------------------------- io

    /** @return true when every byte landed. */
    public static boolean ReadToFile( Context context, String uri, String destinationPath )
    {
        InputStream input = null;
        OutputStream output = null;
        try
        {
            input = context.getContentResolver().openInputStream( Uri.parse( uri ) );
            if( input == null )
                return false;

            File destination = new File( destinationPath );
            File parent = destination.getParentFile();
            if( parent != null )
                parent.mkdirs();

            output = new FileOutputStream( destination, false );
            Copy( input, output );
            return true;
        }
        catch( Exception e )
        {
            return false;
        }
        finally
        {
            Close( input );
            Close( output );
        }
    }

    /** @return true when every byte landed. */
    public static boolean WriteFromFile( Context context, String uri, String sourcePath )
    {
        InputStream input = null;
        OutputStream output = null;
        try
        {
            input = new FileInputStream( new File( sourcePath ) );

            // "rwt" TRUNCATES. Plain "w" leaves whatever was longer than the new content in place,
            // which turns overwriting a big level with a small one into a corrupt file that still
            // parses for its first few kilobytes.
            output = context.getContentResolver().openOutputStream( Uri.parse( uri ), "rwt" );
            if( output == null )
                return false;

            Copy( input, output );
            return true;
        }
        catch( Exception e )
        {
            return false;
        }
        finally
        {
            Close( input );
            Close( output );
        }
    }

    // ---------------------------------------------------------------- helpers

    private static void Copy( InputStream input, OutputStream output ) throws java.io.IOException
    {
        byte[] buffer = new byte[ 81920 ];
        int read;
        while( ( read = input.read( buffer ) ) > 0 )
            output.write( buffer, 0, read );
        output.flush();
    }

    private static String QueryString( Context context, String uri, String column )
    {
        Cursor cursor = null;
        try
        {
            cursor = context.getContentResolver().query( Uri.parse( uri ),
                    new String[]{ column }, null, null, null );
            if( cursor != null && cursor.moveToFirst() && !cursor.isNull( 0 ) )
            {
                String value = cursor.getString( 0 );
                return value == null ? "" : value;
            }
        }
        catch( Exception ignored )
        {
        }
        finally
        {
            Close( cursor );
        }
        return "";
    }

    private static void Close( Cursor cursor )
    {
        if( cursor != null )
        {
            try
            {
                cursor.close();
            }
            catch( Exception ignored )
            {
            }
        }
    }

    private static void Close( java.io.Closeable closeable )
    {
        if( closeable != null )
        {
            try
            {
                closeable.close();
            }
            catch( Exception ignored )
            {
            }
        }
    }
}
