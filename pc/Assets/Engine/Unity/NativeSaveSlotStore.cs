using System;
using System.IO;
using System.Security.Cryptography;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    [Serializable] public sealed class NativeSavePreview {public int format=1;public string stateHash,thumbnail,caption;public bool hasMessageTokens;public string messageTokens;}
    public sealed class NativeSaveSlot
    {
        public int slot;public string path,error;public DateTime modified;public RuntimeState state;public NativeSavePreview preview;
        public bool Occupied=>File.Exists(path);
    }
    // Optional previews are tied to exact state bytes. Old saves load without migration;
    // an interrupted preview write cannot associate an old image with a new state.
    public static class NativeSaveSlotStore
    {
        public static string Hash(string state){using(var hash=SHA256.Create())return Convert.ToBase64String(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(state)));}
        static void AtomicWrite(string path,string content)
        {
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{File.WriteAllText(temp,content);if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);}
            finally{if(File.Exists(temp))File.Delete(temp);}
        }
        public static void Write(string path,RuntimeState state,byte[] thumbnail,string caption,string messageTokens=null)
        {
            string json=JsonUtility.ToJson(state,true);AtomicWrite(path,json);
            var preview=new NativeSavePreview{stateHash=Hash(json),thumbnail=thumbnail==null?"":Convert.ToBase64String(thumbnail),caption=caption??"",hasMessageTokens=messageTokens!=null,messageTokens=messageTokens};
            AtomicWrite(path+".preview.json",JsonUtility.ToJson(preview));
        }
        public static NativeSaveSlot Read(string path,int slot)
        {
            var item=new NativeSaveSlot{slot=slot,path=path};if(!File.Exists(path))return item;
            item.modified=File.GetLastWriteTime(path);
            try
            {
                string json=File.ReadAllText(path);item.state=JsonUtility.FromJson<RuntimeState>(json);
                if(item.state==null||string.IsNullOrEmpty(item.state.contentHash))throw new InvalidDataException("Missing runtime state");
                string sidecar=path+".preview.json";
                if(File.Exists(sidecar))try{var preview=JsonUtility.FromJson<NativeSavePreview>(File.ReadAllText(sidecar));if(preview!=null&&preview.format==1&&preview.stateHash==Hash(json))item.preview=preview;}catch(Exception){/* Optional preview damage never invalidates a state file. */}
            }
            catch(Exception ex){item.state=null;item.error=ex.Message;}
            return item;
        }
    }
}
