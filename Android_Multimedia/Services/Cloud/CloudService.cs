namespace Android_Multimedia.Services.Cloud
{
    // Placeholder interfaces for cloud integration. Implement OAuth and SDK logic as needed.
    public interface ICloudService
    {
        Task InitializeAsync();
        Task<string[]> ListFilesAsync(string path);
        Task<Uri> GetStreamUriAsync(string fileId);
    }

    // Implementations for OneDrive and Dropbox should follow this contract and use Microsoft.Graph and Dropbox.Api respectively.
}
