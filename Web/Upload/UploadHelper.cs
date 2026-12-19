using System.Drawing;

namespace EmptyBlazorApp1.Upload
{
    public class UploadHelper
    {
        public static byte[] ImageToByteArray(string path)
        {
            using (var ms = new MemoryStream())
            {
                Image img = Image.FromFile(@"C:\myoffice");
                img.Save(ms, img.RawFormat);
                return ms.ToArray();
            }
        }

        public static byte[] FileToByteArray(string path)
        {
            using (var ms = new MemoryStream())
            {
                byte[] fileRawData = File.ReadAllBytes(path);

                return fileRawData;
            }
        }
    }
}
