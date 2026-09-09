using System;
using System.Threading;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UnityEngine.Networking;

namespace BH.Core.Utils
{
    public static class WebRequestUtils
    {
        public static async UniTask<byte[]> LoadBytes(string uri, int timeout = 3, CancellationToken token = default)
        {
            using var request = UnityWebRequest.Get(ResourceUtils.ToFileUri(uri));
            request.timeout = timeout;
            
            try
            {
                await request.SendWebRequest().ToUniTask(cancellationToken: token);
            }
            // Cancellation is the caller walking away, not a failed request: a null return would
            // read as "this file is unloadable" and send the caller on to the next step of a job
            // that is already over.
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                BHLogger.LogWarning($"Exception while loading bytes by uri {uri} ({e})", null, nameof(WebRequestUtils));
                return null;
            }

            if (request.result != UnityWebRequest.Result.Success)
            {
                BHLogger.LogWarning($"Can't load resource by url {uri} ({request.result})", null, nameof(WebRequestUtils));
                return null;
            }

            return request.downloadHandler.data;
        }
        // ABSENCE IS AN ANSWER FOR SOME CALLERS, which is what `logFailures` is for and the only
        // reason it exists. A missing file reaches this method as a 404 exception exactly like a
        // broken one, so the decision "is nothing here a fault" cannot be made here - only the
        // caller knows. `StreamingAssetsLevelSource` is the case: a build that ships no builtin
        // levels has no index by design, and its own header promised the ask was silent while this
        // line logged the whole exception object on every level browser opening. Everything else
        // keeps the warning by defaulting to true.
        //
        // The result check below is UNREACHABLE on the UniTask path - `SendWebRequest().ToUniTask()`
        // throws `UnityWebRequestException` for every non-success result rather than returning one -
        // and it is kept rather than deleted because it is the correct handling if this is ever
        // rewritten onto a plain awaiter, and because deleting it would move the failure into the
        // `downloadHandler` read below.
        public static async UniTask<string> LoadText(string uri, int timeout = 3,
            CancellationToken token = default, bool logFailures = true)
        {
            using var request = UnityWebRequest.Get(ResourceUtils.ToFileUri(uri));
            request.timeout = timeout;
            
            try
            {
                await request.SendWebRequest().ToUniTask(cancellationToken: token);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception e)
            {
                if (logFailures)
                    BHLogger.LogWarning($"Exception while loading text by uri {uri} ({e})", null, nameof(WebRequestUtils));
                return null;
            }

            if (request.result != UnityWebRequest.Result.Success)
            {
                if (logFailures)
                    BHLogger.LogWarning($"Can't load resource by url {uri} ({request.result})", null, nameof(WebRequestUtils));
                return null;
            }

            return request.downloadHandler.text;
        }
    }
}