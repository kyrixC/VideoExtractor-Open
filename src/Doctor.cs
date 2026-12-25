using System;
using System.IO;
using System.Web.Script.Serialization;
internal static class Doctor {
    static int Main(string[] args){
        try{
            if(args.Length==1&&args[0]=="--purge-approved"){RuntimeInfo.Purge();return 0;}
            if(args.Length!=0)return 2;
            var root=Path.GetDirectoryName(RuntimeInfo.Root);
            Console.WriteLine(new JavaScriptSerializer().Serialize(RuntimeInfo.Scan(root,true)));
            return 0;
        }catch(Exception e){Console.Error.WriteLine(e.Message);return 2;}
    }
}
