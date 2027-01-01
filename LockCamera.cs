using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using Windows.Media.Capture;
using Windows.Media.MediaProperties;
using Windows.Storage.Streams;

namespace FloatingDock
{
    /// <summary>
    /// Guvenlik kilidi fotografi (varsayilan kapali): alarm calinca kamera acilir, en cok 3 kare ceker, kapanir.
    /// Fotograflar yalniz bu bilgisayarda Resimler\FloatingDock Kilit klasorunde durur; en yeni 30 tanesi kalir.
    /// </summary>
    static class LockCamera
    {
        public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "FloatingDock Kilit");
        static bool busy;

        /// <summary>Kareleri ceker; stop true donerse (kilit acildi) birakir. Kaydedilen sayi; kamera yoksa 0 ve hata metni.</summary>
        public static async Task<(int saved, string error)> Shoot(int count, Func<bool> stop)
        {
            if (busy) return (0, null);
            busy = true;
            int n = 0;
            try
            {
                using var cam = new MediaCapture();
                await cam.InitializeAsync(new MediaCaptureInitializationSettings { StreamingCaptureMode = StreamingCaptureMode.Video, PhotoCaptureSource = PhotoCaptureSource.Auto });
                await Task.Delay(700); // pozlama otursun: ilk kare karanlik olmasin
                Directory.CreateDirectory(Folder);
                for (int i = 0; i < count && !stop(); i++)
                {
                    using var ms = new InMemoryRandomAccessStream();
                    await cam.CapturePhotoToStreamAsync(ImageEncodingProperties.CreateJpeg(), ms);
                    ms.Seek(0);
                    var buf = new byte[ms.Size];
                    await ms.ReadAsync(buf.AsBuffer(), (uint)ms.Size, InputStreamOptions.None);
                    File.WriteAllBytes(Path.Combine(Folder, DateTime.Now.ToString("yyyy-MM-dd HH.mm.ss") + ".jpg"), buf);
                    n++;
                    if (i + 1 < count) await Task.Delay(2500);
                }
                foreach (var f in new DirectoryInfo(Folder).GetFiles("*.jpg").OrderByDescending(f => f.CreationTimeUtc).Skip(30)) f.Delete();
                return (n, null);
            }
            catch (UnauthorizedAccessException) { return (n, Dil.T("Windows kameraya izin vermiyor: Ayarlar → Gizlilik → Kamera")); }
            catch (Exception ex) { Program.Log(ex); return (n, Dil.T("Kamera bulunamadı ya da başka bir uygulama kullanıyor")); }
            finally { busy = false; }
        }

        public static void OpenFolder()
        {
            try { Directory.CreateDirectory(Folder); System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", "\"" + Folder + "\"") { UseShellExecute = true }); } catch (Exception ex) { Program.Log(ex); }
        }
    }
}
