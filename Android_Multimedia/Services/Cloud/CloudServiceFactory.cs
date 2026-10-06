namespace Android_Multimedia.Services.Cloud
{
    public static class CloudServiceFactory
    {
        public static ICloudService Create(string providerName)
        {
            return providerName switch
            {
                "OneDrive" => new OneDriveService(),
                "Dropbox" => new DropboxService(),
                "Google Drive" => new GoogleDriveService(),
                _ => throw new ArgumentException("Unknown cloud provider: " + providerName)
            };
        }
    }
}
