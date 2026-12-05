using LandscapeSprinklerDesigner.Utils;
using System.Diagnostics;
using System.Reflection;
using System.Text;
using TNT.Commons;
using TNT.Utilities;

namespace LandscapeSprinklerDesigner;

public static class Global
{
    public static ApplicationRegistry? userRegistry = null; // Initialized in Main()

    public static void CheckForUpdate(IWin32Window owner, bool showOnlyIfExists = true)
    {
        try
        {
            var licenseKey = FileUtil.GetLicenseKey();
            if (licenseKey == null)
            {
                //MessageBox.Show(owner, "License key could not be found.", "Missing License Key", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string exePath = Assembly.GetExecutingAssembly().Location;
            var exeFolder = Path.GetDirectoryName(exePath);

            if (exeFolder == null) return;

            var process = new Process();

            process.StartInfo.FileName = Path.Combine(exeFolder, "updater\\tnt.updater.exe");
            process.StartInfo.ArgumentList.Add("/i");
            process.StartInfo.ArgumentList.Add(licenseKey.ApplicationId.ToString());
            process.StartInfo.ArgumentList.Add("/a");
            process.StartInfo.ArgumentList.Add(exePath);
            process.StartInfo.ArgumentList.Add("/p");
            process.StartInfo.ArgumentList.Add(licenseKey.ApplicationSecret);
            process.StartInfo.ArgumentList.Add("/e");
            process.StartInfo.ArgumentList.Add(licenseKey.ServiceUrl);
            if (showOnlyIfExists) process.StartInfo.ArgumentList.Add("/s");

            Debug.WriteLine("Checking for update ...");
            Debug.WriteLine($"\tArgs: {string.Join(" ", process.StartInfo.ArgumentList)}");

            if (!File.Exists(process.StartInfo.FileName))
            {
                MessageBox.Show(owner, "The updater executable could not be found. Please reinstall the application to enable update functionality.", "Updater Not Found", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            process.Start();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.Message);
            MessageBox.Show(owner, "The update server is unavailable. Please verify you're connected to the internet and try again.", "Update Server Unavailable", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    public static string getVersion()
    {
        return Assembly.GetExecutingAssembly().GetName().Version?.Let(version =>
        {
            var values = version.ToString().Split('.').Take(3);
            return String.Join(".", values);
        }) ?? "0.0.0";
    }
}