package com.vertoker.bullethero;

/**
 * How a picker answers. Implemented on the C# side by an AndroidJavaProxy, which is the only way a
 * result can travel back out of an Activity started from here.
 *
 * <p>The callback arrives on the Android UI thread, not Unity's - whoever implements it owes the
 * hop. `SafCallbackHelper` is what does it.</p>
 */
public interface BHStorageReceiver
{
    /**
     * @param uri  the picked document or tree uri, or an empty string when the player backed out.
     *             A folder is normalized to its ROOT DOCUMENT uri before it gets here, so every uri
     *             the C# side ever holds is a document uri and nothing has to know about the two
     *             shapes SAF has.
     */
    void OnPicked( String uri );
}
