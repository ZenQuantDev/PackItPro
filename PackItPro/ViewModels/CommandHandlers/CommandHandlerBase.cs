// ViewModels/CommandHandlers/CommandHandlerBase.cs
using System;

namespace PackItPro.ViewModels.CommandHandlers
{
    public abstract class CommandHandlerBase : IDisposable
    {
        protected static void RaiseCanExecuteChanged() => RelayCommand.RequeryAll();

        public virtual void Dispose() { }
    }
}
