package com.vertoker.bullethero;

import android.app.Activity;
import android.app.Fragment;
import android.content.ActivityNotFoundException;
import android.content.Intent;
import android.net.Uri;
import android.os.Bundle;
import android.provider.DocumentsContract;

/**
 * A HEADLESS FRAGMENT, and it exists for exactly one reason: `onActivityResult` is a method on an
 * Activity or a Fragment, and this project has neither of its own - Unity owns the Activity. Adding
 * a fragment with no view to the running Activity is how every plugin in this ecosystem gets a
 * system picker's answer back, and there is no API-only alternative.
 *
 * <p>It removes itself as soon as it has answered, so nothing accumulates across pickers.</p>
 *
 * <p>THE GRANT IS TAKEN HERE, not later. `FLAG_GRANT_PERSISTABLE_URI_PERMISSION` on the intent only
 * makes a grant offerable; `takePersistableUriPermission` on the result is what makes it survive a
 * restart. Doing it anywhere but immediately in `onActivityResult` risks the offer having lapsed.</p>
 */
public class BHStoragePickerFragment extends Fragment
{
    public static final int MODE_TREE = 0;
    public static final int MODE_OPEN_DOCUMENT = 1;
    public static final int MODE_CREATE_DOCUMENT = 2;

    private static final int REQUEST_CODE = 0x42A1;

    private final BHStorageReceiver receiver;
    private final int mode;
    private final String initialUri;
    private final String[] mimeTypes;
    private final String defaultName;

    public BHStoragePickerFragment()
    {
        this.receiver = null;
        this.mode = MODE_TREE;
        this.initialUri = null;
        this.mimeTypes = null;
        this.defaultName = null;
    }

    public BHStoragePickerFragment( BHStorageReceiver receiver, int mode, String initialUri,
                                    String[] mimeTypes, String defaultName )
    {
        this.receiver = receiver;
        this.mode = mode;
        this.initialUri = initialUri;
        this.mimeTypes = mimeTypes;
        this.defaultName = defaultName;
    }

    @Override
    public void onCreate( Bundle savedInstanceState )
    {
        super.onCreate( savedInstanceState );
        setRetainInstance( true );

        if( receiver == null )
        {
            onActivityResult( REQUEST_CODE, Activity.RESULT_CANCELED, null );
            return;
        }

        Intent intent;
        if( mode == MODE_TREE )
        {
            intent = new Intent( Intent.ACTION_OPEN_DOCUMENT_TREE );
            intent.addFlags( Intent.FLAG_GRANT_READ_URI_PERMISSION
                    | Intent.FLAG_GRANT_WRITE_URI_PERMISSION
                    | Intent.FLAG_GRANT_PERSISTABLE_URI_PERMISSION );
        }
        else if( mode == MODE_CREATE_DOCUMENT )
        {
            intent = new Intent( Intent.ACTION_CREATE_DOCUMENT );
            intent.addCategory( Intent.CATEGORY_OPENABLE );
            intent.setType( mimeTypes != null && mimeTypes.length > 0 ? mimeTypes[0] : "*/*" );
            if( defaultName != null && defaultName.length() > 0 )
                intent.putExtra( Intent.EXTRA_TITLE, defaultName );
        }
        else
        {
            intent = new Intent( Intent.ACTION_OPEN_DOCUMENT );
            intent.addCategory( Intent.CATEGORY_OPENABLE );
            intent.addFlags( Intent.FLAG_GRANT_READ_URI_PERMISSION );
            if( mimeTypes != null && mimeTypes.length == 1 )
            {
                intent.setType( mimeTypes[0] );
            }
            else if( mimeTypes != null && mimeTypes.length > 1 )
            {
                // A picker takes ONE type plus a list of extras; setting only the list shows nothing.
                intent.setType( "*/*" );
                intent.putExtra( Intent.EXTRA_MIME_TYPES, mimeTypes );
            }
            else
            {
                intent.setType( "*/*" );
            }
        }

        // Best effort only - Android has never promised to honour it, and a provider that ignores it
        // simply opens wherever it opened last. See https://issuetracker.google.com/issues/291241154
        if( initialUri != null && initialUri.length() > 0 )
            intent.putExtra( DocumentsContract.EXTRA_INITIAL_URI, Uri.parse( initialUri ) );

        // Files this game can actually read. A cloud provider entry that has to be downloaded first
        // hands back a uri whose bytes may not exist yet, which is not a state this project models.
        intent.putExtra( Intent.EXTRA_LOCAL_ONLY, true );

        try
        {
            startActivityForResult( intent, REQUEST_CODE );
        }
        catch( ActivityNotFoundException e )
        {
            onActivityResult( REQUEST_CODE, Activity.RESULT_CANCELED, null );
        }
    }

    @Override
    public void onActivityResult( int requestCode, int resultCode, Intent data )
    {
        if( requestCode != REQUEST_CODE )
            return;

        String result = "";
        if( resultCode == Activity.RESULT_OK && data != null && data.getData() != null )
        {
            Uri picked = data.getData();
            try
            {
                if( mode == MODE_TREE )
                {
                    getActivity().getContentResolver().takePersistableUriPermission( picked,
                            Intent.FLAG_GRANT_READ_URI_PERMISSION
                                    | Intent.FLAG_GRANT_WRITE_URI_PERMISSION );

                    // Normalize a TREE uri into its root DOCUMENT uri. A tree uri cannot be queried
                    // or opened directly, and keeping both shapes alive would make every method
                    // below ask which one it was handed. One shape crosses into C#.
                    result = DocumentsContract.buildDocumentUriUsingTree( picked,
                            DocumentsContract.getTreeDocumentId( picked ) ).toString();
                }
                else
                {
                    result = picked.toString();
                }
            }
            catch( Exception e )
            {
                result = "";
            }
        }

        if( receiver != null )
            receiver.OnPicked( result );

        try
        {
            getFragmentManager().beginTransaction().remove( this ).commitAllowingStateLoss();
        }
        catch( Exception ignored )
        {
        }
    }
}
