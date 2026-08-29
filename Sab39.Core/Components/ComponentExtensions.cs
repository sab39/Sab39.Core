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

    extension(object obj)
    {
        /// <summary>
        /// The same guarded assignment for a type that announces nothing, so that
        /// <c>this.SetProperty(ref field, value)</c> is what every setter says regardless.
        /// </summary>
        /// <remarks>
        /// The priority is load-bearing rather than decorative. Without it this wins for a type that
        /// *does* implement <see cref="IPropertyChange"/>: given two arguments, overload resolution
        /// prefers the candidate that needs no optional argument filled in, and change notification
        /// would stop with nothing to show for it. Lowering this one puts the announcing overloads
        /// back in front wherever they apply.
        ///
        /// No <c>CallerMemberName</c>, because there is nobody to tell.
        /// </remarks>
        [OverloadResolutionPriority(-1)]
        public void SetProperty<T>(ref T field, T value)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return;

            field = value;
        }
    }
}
