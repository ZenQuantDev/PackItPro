// StubInstaller/ViewModels/AppGroup.cs
using System.Collections.Generic;
using System.Linq;

namespace StubInstaller.ViewModels
{
    /// <summary>The apps under one heading of the list. Only what is shown: they install in the order of the package.</summary>
    public class AppGroup : ViewModelBase
    {
        /// <summary>Null for the apps without a group.</summary>
        public string? Name { get; }
        public IReadOnlyList<InstallerItemViewModel> Items { get; }
        public bool CanSelect => Items.Any(i => i.CanSelect);

        internal AppGroup(string? name, IReadOnlyList<InstallerItemViewModel> items)
        {
            (Name, Items) = (name, items);
            foreach (var item in items)
                item.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(InstallerItemViewModel.IsSelected)) OnPropertyChanged(nameof(IsSelected)); };
        }

        /// <summary>The box of the whole group; null when only some are ticked.</summary>
        public bool? IsSelected
        {
            get
            {
                int ticked = Items.Count(i => i.IsSelected);
                return ticked == 0 ? false : ticked == Items.Count(i => i.CanSelect) ? true : null;
            }
            set { foreach (var item in Items) item.IsSelected = value == true; }
        }
    }
}
