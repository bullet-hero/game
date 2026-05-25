namespace BH.Core.Models
{
    public readonly struct ResourceContext
    {
        public readonly string IdentifierDirectory;

        public ResourceContext(string identifierDirectory)
        {
            IdentifierDirectory = identifierDirectory;
        }
        
        public bool IsValid() => !string.IsNullOrWhiteSpace(IdentifierDirectory);
        public bool IsNotValid() => string.IsNullOrWhiteSpace(IdentifierDirectory);
    }
}