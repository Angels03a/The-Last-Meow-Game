using System;

using CommunityToolkit.Mvvm.ComponentModel;

namespace TLMG.Client.ViewModels
{
    public abstract class ViewModelBase : ObservableObject, IDisposable
    {
        public void Dispose()
        {
            OnDisposed();
        }

        protected virtual void OnDisposed()
        {

        }
    }
}