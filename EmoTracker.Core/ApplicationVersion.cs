using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EmoTracker.Core
{
    public static class ApplicationVersion
    {
        static Version sOverride;

        /// <summary>
        /// The tracker version used for package compatibility checks
        /// (e.g. a repository's required_app_version). Defaults to the entry
        /// assembly's version.
        /// </summary>
        public static Version Current
        {
            get
            {
                return sOverride
                    ?? System.Reflection.Assembly.GetEntryAssembly()?.GetName().Version
                    ?? typeof(ApplicationVersion).Assembly.GetName().Version;
            }
        }

        /// <summary>
        /// Sets <see cref="Current"/> explicitly, for hosts with no managed
        /// entry assembly (Android). Call before anything reads the version.
        /// </summary>
        public static void SetCurrent(Version version)
        {
            sOverride = version;
        }
    }
}
