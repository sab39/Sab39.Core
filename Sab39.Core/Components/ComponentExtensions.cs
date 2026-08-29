using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;

namespace Sab39.Core.Components;

public static class ComponentExtensions
{
    extension(IPropertyChange obj)
    {
        public void SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return;

            field = value;
            obj.OnPropertyChanged(propertyName);
        }
    }
    extension(IPropertyValueChange obj)
    {
        public void SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return;

            var old = field;
            field = value;
            obj.OnPropertyChanged(propertyName, old, value);
        }
    }
}
