using Core.Utils;

namespace Core.Services
{
    public struct ResourceContext
    {
        public BasePathType BasePath;
        
        public ResourceContext(BasePathType basePath)
        {
            BasePath = basePath;
        }
    }
}