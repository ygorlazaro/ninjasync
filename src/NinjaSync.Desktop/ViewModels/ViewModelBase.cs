using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace NinjaSync.Desktop.ViewModels;

/// <summary>
/// Classe base para ViewModels do NinjaSync.
/// Implementa INotifyPropertyChanged de forma reutilizável, sem depender
/// de bibliotecas externas de MVVM.
/// </summary>
public abstract class ViewModelBase : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool SetProperty<T>(ref T storage, T value, [CallerMemberName] string? propertyName = null)
    {
        if (Equals(storage, value))
        {
            return false;
        }

        storage = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    protected void OnPropertyChanged(string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    protected void RaiseCollectionChanged<T>(IList<T> collection, NotifyCollectionChangedAction action)
    {
        // Helper para notificar mudanças de coleção quando necessário.
        _ = collection;
        _ = action;
    }
}
