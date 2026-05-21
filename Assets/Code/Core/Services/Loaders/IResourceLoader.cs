using System.Threading;
using BH.SDK.Models.Enum.Resources;
using Core.Services.Registries;
using Cysharp.Threading.Tasks;

namespace Core.Services.Loaders
{
    public interface IResourceLoader
    {
        public UniTask<object> Load(string uri, ResourceType type, CancellationToken token);
        public void Unload(ResourceDescriptor descriptor);
    }
}