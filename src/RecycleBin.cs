using System.Runtime.InteropServices;
namespace VolcaDesk;

// Keep the exact item returned by Windows. Never invoke Explorer's global Undo or
// search the Recycle Bin by filename (several deleted versions can have the same name).
static class RecycleBin {
    const uint Silent=0x4,RenameOnCollision=0x8,NoConfirmation=0x10,NoErrorUI=0x400,
        WarnPermanent=0x4000,RecycleOnDelete=0x80000,EarlyFailure=0x100000;
    const uint RecycleIfPossible=0x80,OverwriteExisting=0x02;
    const int Cancelled=unchecked((int)0x800704C7);

    [ComImport,Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem {}
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true,PreserveSig=false)]
    static extern void SHCreateItemFromParsingName(string path,nint context,in Guid iid,out IShellItem item);
    static IShellItem Item(string path){
        SHCreateItemFromParsingName(path,0,typeof(IShellItem).GUID,out var item);
        return item;
    }

    [ComImport,Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFileOperation {
        void Advise(); void Unadvise();
        void SetOperationFlags(uint flags);
        void SetProgressMessage(); void SetProgressDialog(); void SetProperties(); void SetOwnerWindow();
        void ApplyPropertiesToItem(); void ApplyPropertiesToItems(); void RenameItem(); void RenameItems();
        void MoveItem(IShellItem source,IShellItem folder,[MarshalAs(UnmanagedType.LPWStr)] string name,IProgressSink sink);
        void MoveItems(); void CopyItem(); void CopyItems();
        void DeleteItem(IShellItem source,IProgressSink sink);
        void DeleteItems(); void NewItem();
        void PerformOperations();
        [return:MarshalAs(UnmanagedType.Bool)] bool GetAnyOperationsAborted();
    }

    [ComVisible(true),Guid("04B0F1A7-9490-44BC-96E1-4296A31252E2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IProgressSink {
        void StartOperations();
        void FinishOperations(int result);
        void PreRenameItem(uint flags,nint item,nint name);
        void PostRenameItem(uint flags,nint item,nint name,int result,nint created);
        [PreserveSig] int PreMoveItem(uint flags,nint item,nint folder,nint name);
        void PostMoveItem(uint flags,nint item,nint folder,nint name,int result,nint created);
        void PreCopyItem(uint flags,nint item,nint folder,nint name);
        void PostCopyItem(uint flags,nint item,nint folder,nint name,int result,nint created);
        [PreserveSig] int PreDeleteItem(uint flags,nint item);
        void PostDeleteItem(uint flags,nint item,int result,nint created);
        void PreNewItem(uint flags,nint folder,nint name);
        void PostNewItem(uint flags,nint folder,nint name,nint template,uint attributes,int result,nint created);
        void UpdateProgress(uint total,uint completed);
        void ResetTimer(); void PauseTimer(); void ResumeTimer();
    }
    [ComVisible(true),ClassInterface(ClassInterfaceType.None)]
    sealed class Sink:IProgressSink {
        internal IShellItem? Recycled;
        internal int Result=Cancelled;
        public int PreDeleteItem(uint flags,nint item)=>(flags&RecycleIfPossible)!=0?0:Cancelled;
        public void PostDeleteItem(uint flags,nint item,int result,nint created){
            Result=result;
            if(result>=0 && created!=0)Recycled=(IShellItem)Marshal.GetObjectForIUnknown(created);
        }
        public int PreMoveItem(uint flags,nint item,nint folder,nint name)=>(flags&OverwriteExisting)==0?0:Cancelled;
        public void PostMoveItem(uint flags,nint item,nint folder,nint name,int result,nint created)=>Result=result;
        public void StartOperations(){}
        public void FinishOperations(int result){}
        public void PreRenameItem(uint flags,nint item,nint name){}
        public void PostRenameItem(uint flags,nint item,nint name,int result,nint created){}
        public void PreCopyItem(uint flags,nint item,nint folder,nint name){}
        public void PostCopyItem(uint flags,nint item,nint folder,nint name,int result,nint created){}
        public void PreNewItem(uint flags,nint folder,nint name){}
        public void PostNewItem(uint flags,nint folder,nint name,nint template,uint attributes,int result,nint created){}
        public void UpdateProgress(uint total,uint completed){}
        public void ResetTimer(){}
        public void PauseTimer(){}
        public void ResumeTimer(){}
    }
    static Sink Run(uint flags,Action<IFileOperation,Sink> queue){
        var type=Type.GetTypeFromCLSID(new Guid("3AD05575-8857-4850-9277-11B85BDB8E09"),true)!;
        var op=(IFileOperation)Activator.CreateInstance(type)!;
        try{
            var sink=new Sink();
            op.SetOperationFlags(Silent|NoErrorUI|EarlyFailure|flags);
            queue(op,sink);
            op.PerformOperations();
            Marshal.ThrowExceptionForHR(sink.Result);
            if(op.GetAnyOperationsAborted())throw new OperationCanceledException();
            return sink;
        }finally{Marshal.ReleaseComObject(op);}
    }
    internal static Action Delete(string path){
        var sink=Run(RecycleOnDelete|WarnPermanent|NoConfirmation,(op,s)=>op.DeleteItem(Item(path),s));
        if(sink.Recycled is not {} item)throw new IOException(Path.GetFileName(path));
        return ()=>{
            if(Path.Exists(path))throw new IOException(path);
            Run(RenameOnCollision,(op,s)=>op.MoveItem(item,Item(Path.GetDirectoryName(path)!),Path.GetFileName(path),s));
            if(!File.Exists(path))throw new IOException(path);
        };
    }
}
