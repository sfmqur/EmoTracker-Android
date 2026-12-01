using EmoTracker.Core.Services;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EmoTracker.Core
{
    public class UserDirectory : Singleton<UserDirectory>
    {
        bool mbDev = false;
        string mPath;

        /// <summary>
        /// When set before first use, the user directory is this folder
        /// (created if needed) and logs go to its "logs" subfolder, instead of
        /// the Documents / AppData lookup. Used by platforms with no Documents
        /// folder (Android).
        /// </summary>
        public static string RootOverride { get; set; }

        public static string Path
        {
            get { return Instance.mPath; }
        }

        public static bool IsDevMode
        {
            get { return Instance.mbDev; }
        }

        public static string LogPath
        {
            get
            {
                if (!string.IsNullOrEmpty(RootOverride))
                    return System.IO.Path.Combine(RootOverride, "logs");

                string localPath = IsDevMode ? System.IO.Path.Combine("EmoTracker", "dev") : "EmoTracker";
                return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), localPath, "logs");
            }
        }

        private bool CreateFolder(string path)
        {
            try
            {
                if (!Directory.Exists(path))
                    Directory.CreateDirectory(mPath);

                return true;
            }
            catch
            {
                //  TODO: Log exception
            }

            return false;
        }

        public UserDirectory()
        {
            string userDirectoryLocalPath = "EmoTracker";

            if (Environment.CommandLine.Contains("-dev"))
            {
                userDirectoryLocalPath = System.IO.Path.Combine(userDirectoryLocalPath, "dev");
                mbDev = true;
            }

            if (!string.IsNullOrEmpty(RootOverride))
            {
                mPath = RootOverride;
                if (!CreateFolder(mPath))
                    throw new DirectoryNotFoundException(string.Format("Failed to create or locate user folder at `{0}`", mPath));
                return;
            }

            string docsPath = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), userDirectoryLocalPath);
            if (Directory.Exists(docsPath))
            {
                mPath = docsPath;
                return;
            }

            string appDataPath = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), userDirectoryLocalPath);
            if (Directory.Exists(appDataPath))
            {
                mPath = appDataPath;
                return;
            }

            string backupDataPath = appDataPath;
            if (!Directory.Exists(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)))
            {
                Log.Warn("User Documents directory does not exist");

                mPath = appDataPath;
                backupDataPath = docsPath;
            }
            else
            {
                mPath = docsPath;
                backupDataPath = appDataPath;
            }

            if (!CreateFolder(mPath))
            {
                Log.Warn("Failed to create/find directory {0}", mPath);

                mPath = backupDataPath;
                if (!CreateFolder(mPath))
                {
                    Log.Warn("Failed to create/find directory {0}", mPath);

                    throw new DirectoryNotFoundException(string.Format("Failed to create or locate user folder at either `{0}` or `{1}`", docsPath, appDataPath));
                }
            }
        }
    }
}
