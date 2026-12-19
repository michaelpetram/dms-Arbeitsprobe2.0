
using Contracts.Entities;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Components.Pages.Shared
{
    public class FolderContextMenuController
    {


        public bool showPopup = false;
        public bool showPreview = false;
        public FolderDto? folder = null;



        void Open()
        {
            // Implement the logic to open the selected file
            Console.WriteLine("Open action triggered");
            OpenDocument();
        }
        void EditAttributes()
        {
            // Implement the logic to edit the selected file
            Console.WriteLine("Edit Attributes action triggered");
        }




       
        void Delete()
        {
            // Implement the logic to delete the selected file
            Console.WriteLine("Delete action triggered");
            DeleteFile();
        }


       

        private async Task OpenDocument()
        {
           
        }





        [Parameter]
        public EventCallback<MouseEventArgs> OnClickCallback { get; set; }

        public delegate void MyEventHandler();
        public event MyEventHandler OnChange;
        public event MyEventHandler OnEdit;

        private void ShowPreview() => OnChange?.Invoke();

        private void SaveChanges()
        {
            OnEdit?.Invoke();
            showPopup = false;
        }

        public event MyEventHandler OnDelete;




        private void DeleteFile()
        {
            OnDelete?.Invoke();
            showPopup = false;
        }

    }
}
