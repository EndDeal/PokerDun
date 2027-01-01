using System;
using System.IO;
using UnityEngine;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using System.Runtime.InteropServices;
#endif

namespace PokerDungeon.Presentation.Siege
{
    // Only called after an explicit action on the result preview. No account, file path,
    // save data or run identifier is included in the exported image or chooser text.
    internal static class SiegeResultImage
    {
        private static string FileName => "PokerDun-"+Guid.NewGuid().ToString("N")+".png";

        private static string WriteNew(string directory, byte[] png)
        {
            Directory.CreateDirectory(directory);
            string path=Path.Combine(directory,FileName);
            using var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
            try { stream.Write(png,0,png.Length); stream.Flush(); }
            catch
            {
                stream.Dispose();
                File.Delete(path);
                throw;
            }
            return path;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private const string Mime="image/png";
        private static bool _downloads;
        internal static string SavedMessage => _downloads ? "다운로드 목록에 그림을 저장했어요." :
            "갤러리의 PokerDun 앨범에 저장했어요.";

        private static AndroidJavaObject Activity()
        {
            using var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            return player.GetStatic<AndroidJavaObject>("currentActivity");
        }

        private static AndroidJavaObject ContentUri(string location)
        {
            if (!location.StartsWith("content://",StringComparison.Ordinal)) throw new IOException();
            using var uri=new AndroidJavaClass("android.net.Uri");
            return uri.CallStatic<AndroidJavaObject>("parse",location);
        }

        internal static bool Available(string location)
        {
            try
            {
                using var activity=Activity();
                using var resolver=activity.Call<AndroidJavaObject>("getContentResolver");
                using var uri=ContentUri(location);
                using var stream=resolver.Call<AndroidJavaObject>("openInputStream",uri);
                if (stream==null) return false;
                stream.Call("close");
                return true;
            }
            catch (AndroidJavaException) { return false; }
        }

        internal static string Save(byte[] png)
        {
            using var activity=Activity();
            using var version=new AndroidJavaClass("android.os.Build$VERSION");
            _downloads=version.GetStatic<int>("SDK_INT")<29;
            if (_downloads) return LegacyDownload(activity,png);

            using var resolver=activity.Call<AndroidJavaObject>("getContentResolver");
            using var images=new AndroidJavaClass("android.provider.MediaStore$Images$Media");
            using var collection=images.GetStatic<AndroidJavaObject>("EXTERNAL_CONTENT_URI");
            using var values=new AndroidJavaObject("android.content.ContentValues");
            values.Call("put","_display_name",FileName);
            values.Call("put","mime_type",Mime);
            values.Call("put","relative_path","Pictures/PokerDun");
            values.Call("put","is_pending","1");
            using var uri=resolver.Call<AndroidJavaObject>("insert",collection,values);
            if (uri==null) throw new IOException();
            try
            {
                using var stream=resolver.Call<AndroidJavaObject>("openOutputStream",uri,"w");
                if (stream==null) throw new IOException();
                try
                {
                    var bytes=new sbyte[png.Length];
                    Buffer.BlockCopy(png,0,bytes,0,png.Length);
                    stream.Call("write",bytes);
                }
                finally { stream.Call("close"); }
                values.Call("clear");
                values.Call("put","is_pending","0");
                if (resolver.Call<int>("update",uri,values,null,null)!=1) throw new IOException();
                return uri.Call<string>("toString");
            }
            catch
            {
                resolver.Call<int>("delete",uri,null,null);
                throw;
            }
        }

        // API 26–28: the app owns this directory. The system download entry supplies
        // a grantable content URI without storage permissions or a file:// attachment.
        private static string LegacyDownload(AndroidJavaObject activity, byte[] png)
        {
            using var folder=activity.Call<AndroidJavaObject>("getExternalFilesDir","Download");
            if (folder==null) throw new IOException();
            using var downloads=activity.Call<AndroidJavaObject>("getSystemService","download");
            string path=WriteNew(folder.Call<string>("getAbsolutePath"),png);
            try
            {
                long id=downloads.Call<long>("addCompletedDownload",Path.GetFileName(path),
                    "포커던전 전투 결과",false,Mime,path,png.LongLength,true);
                using var uri=downloads.Call<AndroidJavaObject>("getUriForDownloadedFile",id);
                string location=uri?.Call<string>("toString");
                if (location==null || !location.StartsWith("content://",StringComparison.Ordinal))
                    throw new IOException();
                return location;
            }
            catch
            {
                File.Delete(path);
                throw;
            }
        }

        internal static void Open(string location)
        {
            using var activity=Activity();
            using var uri=ContentUri(location);
            using var intent=new AndroidJavaClass("android.content.Intent");
            using var send=new AndroidJavaObject("android.content.Intent","android.intent.action.SEND");
            using var type=send.Call<AndroidJavaObject>("setType",Mime);
            using var data=send.Call<AndroidJavaObject>("putExtra","android.intent.extra.STREAM",uri);
            using var clip=new AndroidJavaClass("android.content.ClipData");
            using var item=clip.CallStatic<AndroidJavaObject>("newRawUri","포커던전",uri);
            send.Call("setClipData",item);
            using var read=send.Call<AndroidJavaObject>("addFlags",1); // FLAG_GRANT_READ_URI_PERMISSION
            using var chooser=intent.CallStatic<AndroidJavaObject>("createChooser",send,"결과 공유");
            activity.Call("startActivity",chooser);
        }
#else
        internal const string SavedMessage="사진 폴더 안의 PokerDun에 저장했어요.";
        internal static bool Available(string location) => File.Exists(location);

        internal static string Save(byte[] png)
        {
            string folder=Environment.GetFolderPath(Environment.SpecialFolder.MyPictures,
                Environment.SpecialFolderOption.Create);
            if (string.IsNullOrEmpty(folder)) throw new IOException();
            return WriteNew(Path.Combine(folder,"PokerDun"),png);
        }

        internal static void Open(string location)
        {
            using var process=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),
                Arguments="/select,\""+location+"\"",
                UseShellExecute=false
            });
        }
#endif

        // CF_DIB uses bottom-up rows like Texture2D. Swap RGB to BGR and pad each row to 4 bytes.
        private static byte[] Bitmap(Texture2D image)
        {
            int width=image.width,height=image.height;
            int stride=(width*3+3)&~3;
            byte[] pixels=image.GetRawTextureData();
            byte[] bytes=new byte[40+stride*height];
            using var writer=new BinaryWriter(new MemoryStream(bytes));
            writer.Write(40);
            writer.Write(width);
            writer.Write(height);
            writer.Write((short)1);
            writer.Write((short)24);
            writer.Write(0);
            writer.Write(stride*height);
            for (int y=0;y<height;y++)
            {
                int dst=40+y*stride;
                for (int src=y*width*3;src<(y+1)*width*3;src+=3)
                {
                    bytes[dst++]=pixels[src+2];
                    bytes[dst++]=pixels[src+1];
                    bytes[dst++]=pixels[src];
                }
            }
            return bytes;
        }

        internal static void Copy(Texture2D image)
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            byte[] bitmap=Bitmap(image);
            var handle=GlobalAlloc(2,(UIntPtr)bitmap.Length); // GMEM_MOVEABLE
            if (handle==IntPtr.Zero) throw new IOException();
            try
            {
                var pointer=GlobalLock(handle);
                if (pointer==IntPtr.Zero) throw new IOException();
                try { Marshal.Copy(bitmap,0,pointer,bitmap.Length); }
                finally { GlobalUnlock(handle); }
                var window=GetActiveWindow();
                if (window==IntPtr.Zero || !OpenClipboard(window)) throw new IOException();
                try
                {
                    if (!EmptyClipboard() || SetClipboardData(8,handle)==IntPtr.Zero) throw new IOException();
                    handle=IntPtr.Zero; // Clipboard owns the data after a successful transfer.
                }
                finally { CloseClipboard(); }
            }
            finally { if (handle!=IntPtr.Zero) GlobalFree(handle); }
#else
            throw new PlatformNotSupportedException();
#endif
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [DllImport("kernel32.dll")] private static extern IntPtr GlobalAlloc(uint flags,UIntPtr bytes);
        [DllImport("kernel32.dll")] private static extern IntPtr GlobalLock(IntPtr memory);
        [DllImport("kernel32.dll")] private static extern bool GlobalUnlock(IntPtr memory);
        [DllImport("kernel32.dll")] private static extern IntPtr GlobalFree(IntPtr memory);
        [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
        [DllImport("user32.dll")] private static extern bool OpenClipboard(IntPtr window);
        [DllImport("user32.dll")] private static extern bool CloseClipboard();
        [DllImport("user32.dll")] private static extern bool EmptyClipboard();
        [DllImport("user32.dll")] private static extern IntPtr SetClipboardData(uint format,IntPtr memory);
#endif
    }
}
