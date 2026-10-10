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
        // logFailures exists because absence can be an answer: a missing file arrives as a 404 exception like
        // a broken one, and only the caller knows. The result check below is UNREACHABLE on the UniTask path
        // (it throws on non-success); kept for a plain awaiter, else the failure moves into downloadHandler.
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