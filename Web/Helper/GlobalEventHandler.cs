namespace Helper
{
    public class GlobalEventHandler
    {
        public delegate void MyEventHandler();
        public event MyEventHandler OnShowVersionList;

        public Guid Guid;

        public void HandleShowVersionList(Guid fileEntryId)
        {
            Guid = fileEntryId;
            OnShowVersionList?.Invoke();   // needed if raised from outside the render context
        }
    }
}
