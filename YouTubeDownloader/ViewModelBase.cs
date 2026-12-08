using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;

namespace YouTubeDownloader;

/// <summary>
/// מחלקת בסיס לכל מודלי הצמה (ViewModels) ביישום.
/// מיישמת את INotifyPropertyChanged לצורך עדכון אוטומטי של הממשק.
/// </summary>
public abstract class ViewModelBase : INotifyPropertyChanged, IDisposable
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool SetProperty<T>(ref T storage, T value, [CallerMemberName] string? propertyName = null)
    {
        if (Equals(storage, value)) return false;
        storage = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    protected void OnPropertyChanged(string? propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    protected void OnPropertyChanged<T>(params Expression<Func<T>>[] propertyExpressions)
    {
        foreach (var expr in propertyExpressions)
        {
            if (expr.Body is MemberExpression member)
                OnPropertyChanged(member.Member.Name);
        }
    }

    public virtual void Dispose()
    {
        PropertyChanged = null!;
        GC.SuppressFinalize(this);
    }
}

/// <summary>
_ helper להעברת אוסף עם התראות על שינויים (נוח ליצירת רשימות במהירות).
/// </summary>
public static class ObservableCollectionExtensions
{
    public static void AddRange<T>(this ObservableCollection<T> collection, IEnumerable<T> items)
    {
        foreach (var item in items) collection.Add(item);
    }
}
