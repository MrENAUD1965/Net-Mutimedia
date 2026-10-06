using Android.App;
using Android.Views;
using Android.Util;
using System;

namespace Android_Multimedia
{
    public static class ResourceHelpers
    {
        // Extension method: Safe find view by resource name. Returns null when id missing or view not found.
        public static T? SafeFindViewByName<T>(this Activity activity, string name) where T : View
        {
            return SafeFindViewByName<T>(activity, name, "");
        }

        // Non-extension variant with optional tag for logging
        public static T? SafeFindViewByName<T>(Activity activity, string name, string tag = "") where T : View
        {
            string logTag = string.IsNullOrEmpty(tag) ? activity.GetType().Name : tag;
            try
            {
                if (activity == null)
                {
                    Log.Warn(logTag, "Activity is null in SafeFindViewByName");
                    return null;
                }
                int id = activity.Resources.GetIdentifier(name, "id", activity.PackageName);
                Log.Debug(logTag, name + " id=" + id);
                if (id == 0)
                {
                    Log.Warn(logTag, $"Resource id lookup failed for '{name}'");
                    return null;
                }
                var v = activity.FindViewById<T>(id);
                if (v == null) Log.Warn(logTag, $"FindViewById returned null for '{name}' (id={id})");
                return v;
            }
            catch (Exception ex)
            {
                Log.Warn(logTag, $"SafeFindViewByName({name}) failed: {ex.Message}");
                return null;
            }
        }

        // Safe finder by numeric id: returns null when id==0 or FindViewById returns null
        public static T? SafeFindViewById<T>(this Activity activity, int id) where T : View
        {
            try
            {
                if (activity == null)
                {
                    Log.Warn("ResourceHelpers", "Activity is null in SafeFindViewById");
                    return null;
                }
                if (id == 0)
                {
                    Log.Warn(activity.GetType().Name, $"Invalid resource id 0 passed to SafeFindViewById");
                    return null;
                }
                // Validate that the id corresponds to a real resource name. GetResourceName
                // will throw a NotFoundException when the id is not a valid resource id
                // (this prevents passing arbitrary small integers that can cause Java-side
                // IllegalArgumentException on some platform calls).
                try
                {
                    var resName = activity.Resources.GetResourceName(id);
                    Log.Debug("ResourceHelpers", $"Validated resource id {id} -> {resName}");
                }
                catch (Android.Content.Res.Resources.NotFoundException)
                {
                    Log.Warn(activity.GetType().Name, $"Resource id {id} is not a valid resource");
                    return null;
                }
                var v = activity?.FindViewById<T>(id);
                if (v == null) Log.Warn(activity.GetType().Name, $"FindViewById returned null for id {id}");
                return v;
            }
            catch (Exception ex)
            {
                Log.Warn("ResourceHelpers", $"SafeFindViewById({id}) failed: {ex.Message}");
                return null;
            }
        }
    }
}
