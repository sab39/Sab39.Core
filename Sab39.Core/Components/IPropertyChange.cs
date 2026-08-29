using System;
using System.Collections.Generic;
using System.Text;

namespace Sab39.Core.Components;

public interface IPropertyChange
{
    void OnPropertyChanged(string? propertyName);
}
