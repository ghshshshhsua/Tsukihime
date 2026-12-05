using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
namespace Moonlit.Core
{
    // Version 2 authenticates the encrypted index and each independently encrypted
    // payload. TSUKIPD2 allows paths with identical content to share a payload.
    // Version 1 is retained for local development fixtures.
    public sealed class IndexedResourcePack : IDisposable
    {
        public sealed class Entry
        {
            public string Path { get; internal set; }
            public long Offset { get; internal set; }
            public long Length { get; internal set; }
            public long CipherLength { get; internal set; }
            internal byte[] Hash,IV,Mac;
            public string Sha256=>BitConverter.ToString(Hash).Replace("-", "").ToLowerInvariant();
        }
        readonly FileStream stream;
        readonly string filename;
        readonly Dictionary<string,Entry> entries=new Dictionary<string,Entry>(StringComparer.OrdinalIgnoreCase);
        public bool Encrypted {get;private set;}
        public int Count=>entries.Count;
        public IEnumerable<Entry> Entries=>entries.Values;
        public IndexedResourcePack(string path)
        {
            filename=path;stream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.RandomAccess);
            try
            {
                using(var reader=new BinaryReader(stream,new UTF8Encoding(false,true),true))
                {
                    if(stream.Length<20)throw new InvalidDataException("Truncated resource header");
                    string magic=Encoding.ASCII.GetString(reader.ReadBytes(8));
                    if(magic=="TSUKIPK1")ReadLegacy(reader);
                    else if(magic=="TSUKIPK2"||magic=="TSUKIPD2")ReadEncrypted(reader,magic=="TSUKIPD2");
                    else throw new InvalidDataException("Invalid resource pack signature");
                }
            }
            catch{stream.Dispose();throw;}
        }
        void ReadLegacy(BinaryReader reader)
        {
            long index=reader.ReadInt64();int count=reader.ReadInt32();
            if(index<20||index>stream.Length||count<0||count>1000000||count>(stream.Length-index)/53)throw new InvalidDataException("Invalid resource pack index bounds");
            stream.Position=index;ReadEntries(reader,count,index,false);ValidatePayloadLayout(index,20);
        }
        void ReadEncrypted(BinaryReader reader,bool sharedPayloads)
        {
            Encrypted=true;
            if(stream.Length<76)throw new InvalidDataException("Truncated encrypted header");
            long index=reader.ReadInt64(),cipherLength=reader.ReadInt64();int count=reader.ReadInt32();byte[] iv=reader.ReadBytes(16),mac=reader.ReadBytes(32);
            if(index<76||index>stream.Length||cipherLength<16||cipherLength%16!=0||cipherLength!=stream.Length-index||cipherLength>128L*1024*1024||count<0||count>1000000)throw new InvalidDataException("Invalid encrypted index bounds");
            stream.Position=0;byte[] header=reader.ReadBytes(44);
            VerifyMac(stream,index,cipherLength,mac,Encoding.ASCII.GetBytes("index"),header);
            stream.Position=index;
            using(var bounded=new BoundedReadStream(stream,cipherLength))
            using(var aes=CreateCipher(iv))
            using(var decrypted=new CryptoStream(bounded,aes.CreateDecryptor(),CryptoStreamMode.Read))
            using(var plain=new MemoryStream())
            {
                decrypted.CopyTo(plain);plain.Position=0;
                if(count>plain.Length/109)throw new InvalidDataException("Invalid encrypted entry count");
                using(var indexReader=new BinaryReader(plain,new UTF8Encoding(false,true),true))ReadEntries(indexReader,count,index,true);
            }
            ValidatePayloadLayout(index,76,sharedPayloads);
        }
        void ReadEntries(BinaryReader reader,int count,long index,bool encrypted)
        {
            var input=reader.BaseStream;
            for(int i=0;i<count;i++)
            {
                int length=reader.ReadInt32(),tail=encrypted?104:48;
                if(length<1||length>4096||length>input.Length-input.Position-tail)throw new InvalidDataException("Invalid resource path length");
                string name=new UTF8Encoding(false,true).GetString(reader.ReadBytes(length));ValidatePath(name);
                var entry=new Entry{Path=name,Offset=reader.ReadInt64(),Length=reader.ReadInt64()};
                if(encrypted){entry.CipherLength=reader.ReadInt64();entry.IV=reader.ReadBytes(16);entry.Hash=reader.ReadBytes(32);entry.Mac=reader.ReadBytes(32);}
                else{entry.CipherLength=entry.Length;entry.Hash=reader.ReadBytes(32);}
                long start=encrypted?76:20;
                if(entry.Offset<start||entry.Length<0||entry.Offset>index||entry.CipherLength<0||entry.CipherLength>index-entry.Offset||entry.Hash.Length!=32||entries.ContainsKey(name))throw new InvalidDataException("Invalid or duplicate resource entry: "+name);
                if(encrypted&&(entry.CipherLength<16||entry.CipherLength%16!=0||entry.Length/16!=entry.CipherLength/16-1||entry.IV.Length!=16||entry.Mac.Length!=32))throw new InvalidDataException("Invalid cipher payload size: "+name);
                entries.Add(name,entry);
            }
            if(input.Position!=input.Length)throw new InvalidDataException("Unexpected trailing index bytes");
        }
        void ValidatePayloadLayout(long index,long start,bool sharedPayloads=false)
        {
            long end=start;
            Entry previous=null;
            foreach(var entry in entries.Values.OrderBy(e=>e.Offset).ThenBy(e=>e.CipherLength))
            {
                if(sharedPayloads && previous!=null && entry.Offset==previous.Offset)
                {
                    if(entry.Length!=previous.Length || entry.CipherLength!=previous.CipherLength ||
                        !Equal(entry.IV,previous.IV) || !Equal(entry.Hash,previous.Hash) || !Equal(entry.Mac,previous.Mac))
                        throw new InvalidDataException("Shared resource payload metadata mismatch");
                    continue;
                }
                if(entry.Offset!=end)throw new InvalidDataException("Overlapping or unindexed resource payload");
                end=checked(entry.Offset+entry.CipherLength);
                previous=entry;
            }
            if(end!=index)throw new InvalidDataException("Unindexed resource bytes");
        }
        static Aes CreateCipher(byte[] iv)
        {
            var aes=ResourcePackCryptography.CreateAes();aes.KeySize=256;aes.Mode=CipherMode.CBC;aes.Padding=PaddingMode.PKCS7;aes.Key=ResourcePackKeys.Encryption;aes.IV=iv;return aes;
        }
        static bool Equal(byte[] a,byte[] b)
        {if(a.Length!=b.Length)return false;int difference=0;for(int i=0;i<a.Length;i++)difference|=a[i]^b[i];return difference==0;}
        static void VerifyMac(Stream input,long offset,long length,byte[] expected,params byte[][] prefixes)
        {
            using(var hmac=ResourcePackCryptography.CreateHash(true))
            {
                foreach(var prefix in prefixes)hmac.TransformBlock(prefix,0,prefix.Length,prefix,0);
                input.Position=offset;byte[] buffer=new byte[65536];
                while(length>0){int n=input.Read(buffer,0,(int)Math.Min(buffer.Length,length));if(n==0)throw new EndOfStreamException();hmac.TransformBlock(buffer,0,n,buffer,0);length-=n;}
                hmac.TransformFinalBlock(Array.Empty<byte>(),0,0);
                if(!Equal(hmac.Hash,expected))throw new InvalidDataException("Encrypted resource authentication failed");
            }
        }
        static void ValidatePath(string path)
        {
            if(path.StartsWith("/")||path.IndexOf('\\')>=0||path.IndexOf(':')>=0||path.Any(c=>char.IsControl(c)||"<>|?*".IndexOf(c)>=0)||path.Split('/').Any(p=>p.Length==0||p=="."||p==".."))throw new InvalidDataException("Unsafe resource path");
        }
        public bool Contains(string path)=>entries.ContainsKey(path);
        public Entry GetEntry(string path)=>entries.TryGetValue(path,out var entry)?entry:throw new FileNotFoundException("Resource missing from pack",path);
        public byte[] ReadAllBytes(string path)
        {
            var entry=GetEntry(path);if(entry.Length>int.MaxValue)throw new IOException("Resource too large for memory read");
            using(var target=new MemoryStream((int)entry.Length)){CopyTo(path,target);return target.ToArray();}
        }
        public void CopyTo(string path,Stream target)
        {
            var entry=GetEntry(path);
            using(var source=new FileStream(filename,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.SequentialScan))
            {
                // Authenticate before releasing even the first plaintext byte.
                if(Encrypted)VerifyMac(source,entry.Offset,entry.CipherLength,entry.Mac,Encoding.ASCII.GetBytes("entry"),entry.IV);
                source.Position=entry.Offset;
                using(var bounded=new BoundedReadStream(source,entry.CipherLength))
                {
                    if(Encrypted)
                    {
                        using(var aes=CreateCipher(entry.IV))using(var plaintext=new CryptoStream(bounded,aes.CreateDecryptor(),CryptoStreamMode.Read))CopyPlaintext(plaintext,target,entry);
                    }
                    else CopyPlaintext(bounded,target,entry);
                }
            }
        }
        static void CopyPlaintext(Stream input,Stream target,Entry entry)
        {
            byte[] buffer=new byte[65536];long total=0;
            using(var hash=ResourcePackCryptography.CreateHash(false))
            {
                int n;while((n=input.Read(buffer,0,buffer.Length))>0){total+=n;if(total>entry.Length)throw new InvalidDataException("Resource plaintext length mismatch");hash.TransformBlock(buffer,0,n,buffer,0);target.Write(buffer,0,n);}
                hash.TransformFinalBlock(Array.Empty<byte>(),0,0);
                if(total!=entry.Length||!Equal(hash.Hash,entry.Hash))throw new InvalidDataException("Resource checksum mismatch: "+entry.Path);
            }
        }
        sealed class BoundedReadStream : Stream
        {
            readonly Stream source;long remaining;
            public BoundedReadStream(Stream source,long length){this.source=source;remaining=length;}
            public override int Read(byte[] buffer,int offset,int count){if(remaining==0)return 0;int read=source.Read(buffer,offset,(int)Math.Min(count,remaining));if(read==0)throw new EndOfStreamException();remaining-=read;return read;}
            public override bool CanRead=>true;public override bool CanWrite=>false;public override bool CanSeek=>false;
            public override long Length=>throw new NotSupportedException();public override long Position{get=>throw new NotSupportedException();set=>throw new NotSupportedException();}
            public override void Flush(){}public override long Seek(long offset,SeekOrigin origin)=>throw new NotSupportedException();public override void SetLength(long value)=>throw new NotSupportedException();public override void Write(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
        }
        public void Dispose()=>stream.Dispose();
    }
}
