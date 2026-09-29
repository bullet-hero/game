using System;
using System.Reflection;
using System.Threading;
using BH.Services.Shared.Steam;
using Cysharp.Threading.Tasks;
using Steamworks;
using Steamworks.Data;

namespace BH.Specifics.Steam
{
    // CONTENT DESCRIPTORS GO UP IN A SECOND UPDATE, THROUGH REFLECTION, and both halves of that are
    // forced by Facepunch.Steamworks. Its Ugc.Editor has no descriptor API at all: the update handle is
    // opened and submitted inside Editor.SubmitAsync, so nothing can be added between the two. The
    // native calls exist, but only on the internal ISteamUGC (SteamUGC.Internal) - StartItemUpdate,
    // AddContentDescriptor/RemoveContentDescriptor, SubmitItemUpdate - so this opens a handle of its own
    // on the item the main submit just wrote and sends the full set. Steam records it as one more
    // update in the item's history.
    //
    // EVERY STEP FAILS SOFT. A Facepunch upgrade that renames a member, or IL2CPP stripping one (the
    // link.xml beside this file preserves them), turns into a warning on a publish that otherwise
    // succeeded, never into a failed publish. Replace this with a public API if Facepunch grows one.

    /// <summary> Sets a Workshop item's Steam content descriptors. </summary>
    public static class SteamContentDescriptors
    {
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        // Our mask bit, then Steam's EUGCContentDescriptorID value.
        private static readonly (WorkshopContentDescriptors Flag, int SteamId)[] Map =
        {
            (WorkshopContentDescriptors.SomeNudity, 1),
            (WorkshopContentDescriptors.ViolenceOrGore, 2),
            (WorkshopContentDescriptors.AdultOnlySexualContent, 3),
            (WorkshopContentDescriptors.FrequentNudity, 4),
            (WorkshopContentDescriptors.MatureContent, 5),
        };

        /// <summary> Replaces the item's descriptors with <paramref name="set"/>. Null when it landed,
        /// otherwise why not. </summary>
        public static async UniTask<string> ApplyAsync(PublishedFileId item, WorkshopContentDescriptors set,
            CancellationToken token)
        {
            try
            {
                var assembly = typeof(SteamUGC).Assembly;
                var ugc = typeof(SteamUGC).GetProperty("Internal", Any)?.GetValue(null);
                var ugcType = assembly.GetType("Steamworks.ISteamUGC");
                var idType = assembly.GetType("Steamworks.UGCContentDescriptorID");
                if (ugc == null || ugcType == null || idType == null) return "this Steamworks build exposes no descriptor API.";

                var start = ugcType.GetMethod("StartItemUpdate", Any);
                var add = ugcType.GetMethod("AddContentDescriptor", Any);
                var remove = ugcType.GetMethod("RemoveContentDescriptor", Any);
                var submit = ugcType.GetMethod("SubmitItemUpdate", Any);
                if (start == null || add == null || remove == null || submit == null)
                    return "this Steamworks build exposes no descriptor API.";

                var handle = start.Invoke(ugc, new object[] { SteamClient.AppId, item });
                foreach (var (flag, steamId) in Map)
                {
                    var id = Enum.ToObject(idType, steamId);
                    (set.HasFlag(flag) ? add : remove).Invoke(ugc, new[] { handle, id });
                }

                var call = submit.Invoke(ugc, new[] { handle, (object)null });
                var callType = call.GetType();
                var isCompleted = callType.GetProperty("IsCompleted", Any);
                var getResult = callType.GetMethod("GetResult", Any);
                if (isCompleted == null || getResult == null) return "the submit could not be awaited.";

                // Steam's callbacks are pumped every frame by SteamRuntime, which is what completes it.
                while (!(bool)isCompleted.GetValue(call))
                    await UniTask.Yield(PlayerLoopTiming.Update, token);

                var answer = getResult.Invoke(call, null);
                if (answer == null) return "Steam gave no answer.";

                var result = (Result)answer.GetType().GetField("Result", Any)!.GetValue(answer);
                return result == Result.OK ? null : $"Steam answered {result}.";
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                return (exception.InnerException ?? exception).Message;
            }
        }
    }
}
