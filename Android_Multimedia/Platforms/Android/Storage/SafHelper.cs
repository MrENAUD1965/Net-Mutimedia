using Android.Content;

namespace Android_Multimedia.Platforms.Android.Storage
{
    public static class SafHelper
    {
        public const int PickFileRequestCode = 1001;

        public static void LaunchFilePicker(Activity activity, string mimeType = "*/*")
        {
            Intent intent = new Intent(Intent.ActionOpenDocument);
            intent.AddCategory(Intent.CategoryOpenable);
            intent.SetType(mimeType);
            activity.StartActivityForResult(intent, PickFileRequestCode);
        }
    }
}
