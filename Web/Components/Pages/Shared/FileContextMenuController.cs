using Contracts.Entities;
using Contracts.Entities;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;


namespace Components.Pages.Shared
{
    public class FileContextMenuController
    {


        public bool showPopup = false;
        public bool showPreview = false;
        public FileEntryDto? file = null;



      public  void Open()
        {
            // Implement the logic to open the selected file
            Console.WriteLine("Open action triggered");
            OpenDocument();
        }
        public void EditAttributes()
        {
            // Implement the logic to edit the selected file
            Console.WriteLine("Edit Attributes action triggered");
        }




       public  void Download()
        {
            // Implement the logic to download the selected file
            Console.WriteLine("Download action triggered");
            DownloadFileFromStream();
        }
        public void Delete()
        {
            // Implement the logic to delete the selected file
            Console.WriteLine("Delete action triggered");
            DeleteFile();
        }


        private async Task DownloadFileFromStream()
        {
            if (file != null)
            {
                var fileContent = file.CurrentVersion.Content;
                System.IO.File.WriteAllBytes($"C:\\myoffice\\Downloads\\{file.Id}.{file.Name}", fileContent);
            }

        }

        private async Task OpenDocument()
        {
            DownloadFileFromStream();

            
            var url = $"myoffice://open?file=C:\\myoffice\\Downloads\\{file.Id}.{file.Name}";
            //NavigationManager.NavigateTo(url, forceLoad: true);
            //StateHasChanged();
        }





        [Parameter]
        public EventCallback<MouseEventArgs> OnClickCallback { get; set; }

        public delegate void MyEventHandler();
        public event MyEventHandler OnChange;
        public event MyEventHandler OnEdit;

        public void ShowPreview() => OnChange?.Invoke();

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
