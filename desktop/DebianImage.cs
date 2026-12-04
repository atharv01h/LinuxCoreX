using System;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace CoreX {
    internal static class DebianImage {
        public const string FileName="debian-13-nocloud-amd64.qcow2";
        const string BaseUrl="https://cloud.debian.org/images/cloud/trixie/latest/";
        public static async Task<string> Download(string destination){
            if(File.Exists(destination))throw new IOException("Choose a new output filename.");
            string temp=Path.Combine(Path.GetDirectoryName(destination),".linuxcore-"+Guid.NewGuid().ToString("N")+".part");
            try{
                ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
                using(var client=new WebClient()){
                    var sums=await client.DownloadStringTaskAsync(new Uri(BaseUrl+"SHA512SUMS"));
                    var m=Regex.Match(sums,@"(?m)^([0-9a-fA-F]{128})\s+\*?"+Regex.Escape(FileName)+@"\r?$");
                    if(!m.Success)throw new InvalidDataException("Debian's checksum list does not contain this image.");
                    string expected=m.Groups[1].Value;
                    await client.DownloadFileTaskAsync(new Uri(BaseUrl+FileName),temp);
                    string actual=await Task.Run(delegate{using(var sha=SHA512.Create())using(var f=File.OpenRead(temp))return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","");});
                    if(!actual.Equals(expected,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("SHA-512 mismatch. Discarding incomplete download.");
                    File.Move(temp,destination);
                    return destination+"\r\nSHA-512 "+actual.ToLowerInvariant()+"\r\nVerified against the checksum list retrieved from Debian over HTTPS.";
                }
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
    }
}
