using System.Threading;
using BH.Core.Models;
using BH.Core.Services.Registries;
using BH.SDK.Models.Enums.Resources;
using Cysharp.Threading.Tasks;

namespace BH.Core.Services.Loaders
{
    public interface IResourceLoader
    {
        public UniTask<object> Load(string uri, ResourceType type, ResourceContext context, CancellationToken token);
        public void Unload(ResourceDescriptor descriptor);
    }
}