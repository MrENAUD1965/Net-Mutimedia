using Android.Views;
using System;

namespace Android_Multimedia
{
    // Simple IOnClickListener wrapper to call an Action
    public class ViewClickListener : Java.Lang.Object, View.IOnClickListener
    {
        private readonly Action action;
        public ViewClickListener(Action a) { action = a; }
        public void OnClick(View? v) => action?.Invoke();
    }
}
