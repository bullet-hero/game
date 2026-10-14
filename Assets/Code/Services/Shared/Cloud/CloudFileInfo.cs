using System;

namespace BH.Services.Shared.Cloud
{
    /// <summary> One file as a cloud store lists it. </summary>
    public readonly struct CloudFileInfo
    {
        /// <summary> The cloud name, as <see cref="CloudPaths"/> spells it. </summary>
        public readonly string Name;

        public readonly long Size;
        public readonly DateTime ModifiedUtc;

        public CloudFileInfo(string name, long size, DateTime modifiedUtc)
        {
            Name = name;
            Size = size;
            ModifiedUtc = modifiedUtc;
        }
    }
}
