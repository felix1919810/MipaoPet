using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;

// This process, not PowerShell, must own the image that Swap replaces.
[assembly:AssemblyVersion("1.0.0.0")]
internal static class RunningSwap {
    static int Main(string[] args){
        try{
            string self=Assembly.GetExecutingAssembly().Location;
            string dir=Path.GetDirectoryName(self);
            string staged=Path.Combine(dir,"next.tmp");
            if(args.Length!=1 || !File.Exists(staged) || File.Exists(Path.Combine(dir,"Mipao.previous")))return 2;
            var api=Assembly.Load(File.ReadAllBytes(args[0])).GetType("Mipao.Updater",true);
            var swap=api.GetMethod("Swap",BindingFlags.Static|BindingFlags.NonPublic);
            string tag="v"+api.Assembly.GetName().Version.ToString(3);
            byte[] signature=File.ReadAllBytes(args[0]+".sig");
            Console.WriteLine("Running image: "+FileVersionInfo.GetVersionInfo(self).FileVersion);
            swap.Invoke(null,new object[]{staged,self,tag,signature});
            var disk=AssemblyName.GetAssemblyName(self).Version;
            Console.WriteLine("After swap: FileVersionInfo="+FileVersionInfo.GetVersionInfo(self).FileVersion+", disk="+disk);
            return disk==api.Assembly.GetName().Version?0:3;
        }catch(Exception e){
            Console.WriteLine(e.GetBaseException());
            return 1;
        }
    }
}
