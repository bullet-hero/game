namespace Core.Services
{
    public struct ResourceContext
    {
        public string BasePath;
        
        public ResourceContext(string basePath)
        {
            BasePath = basePath;
        }
    }
}