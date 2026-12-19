using Contracts.Entities;

namespace Components.Pages.File.Model
{
    public class FileFolderModel
    {
        public FolderDto? Folder { get; set; }

        public FileEntryDto? File { get; set; }

        public Guid Id
        {
            get
            {
                if (Folder != null)
                {
                    return Folder.Id;
                }
                else if (File != null)
                {
                    return File.Id;
                }
                else
                {
                    return Guid.NewGuid();
                }
            }
        }   


        public string Description
        {
            get
            {
                if (Folder != null)
                {
                    return Folder.Description;
                }
                else if (File != null)
                {
                    return "";
                }
                else
                {
                    return string.Empty;
                }
            }
        }   

        public string Name
        {
            get
            {
                if (Folder != null)
                {
                    return Folder.Name;
                }
                else if (File != null)
                {
                    return File.Name;
                }
                else
                {
                    return string.Empty;
                }
            }
        }

        public string Author
        {
            get
            {
                if (Folder != null)
                {
                    return "";
                }
                else if (File != null)
                {
                    return "";
                }
                else
                {
                    return string.Empty;
                }
            }
        }

        public FileFolderModel(FolderDto? folder, FileEntryDto? file)
        {
            Folder = folder;
            File = file;
        }


        public static List<FileFolderModel> GetFileFolderModels(List<FolderDto> folders, List<FileEntryDto> files)
        {
            List<FileFolderModel> fileFolderModels = new List<FileFolderModel>();
            foreach (var folder in folders)
            {
                fileFolderModels.Add(new FileFolderModel(folder, null));
            }
            foreach (var file in files)
            {
                fileFolderModels.Add(new FileFolderModel(null, file));
            }
            return fileFolderModels;
        }

    }
}
