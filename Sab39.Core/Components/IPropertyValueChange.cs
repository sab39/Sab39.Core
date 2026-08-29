using System;
using System.Collections.Generic;
using System.Text;

namespace Sab39.Core.Components;

public interface IPropertyValueChange
{
    void OnPropertyChanged<T>(string? propertyName, T oldValue, T newValue);
}
