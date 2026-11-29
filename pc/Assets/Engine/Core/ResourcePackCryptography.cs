using System;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Text;
namespace Moonlit.Core
{
    // Unity's Mono CSP/CNG classes use managed algorithms. Windows CNG provides
    // the same standard primitives with CPU acceleration, without changing format.
    internal static class ResourcePackCryptography
    {
        internal static bool Native=>Environment.OSVersion.Platform==PlatformID.Win32NT;
        internal static HashAlgorithm CreateHash(bool authenticated)
        {
            if(Native)return new NativeHash(authenticated?ResourcePackKeys.Authentication:null);
            return authenticated?(HashAlgorithm)new HMACSHA256(ResourcePackKeys.Authentication):SHA256.Create();
        }
        internal static Aes CreateAes()=>Native?(Aes)new NativeAes():Aes.Create();
        static void Check(int status){if(status!=0)throw new CryptographicException("Windows CNG failed: 0x"+status.ToString("X8"));}
        [DllImport("bcrypt.dll",CharSet=CharSet.Unicode)]static extern int BCryptOpenAlgorithmProvider(out IntPtr algorithm,string name,string implementation,uint flags);
        [DllImport("bcrypt.dll")]static extern int BCryptCloseAlgorithmProvider(IntPtr algorithm,uint flags);
        [DllImport("bcrypt.dll")]static extern int BCryptCreateHash(IntPtr algorithm,out IntPtr hash,IntPtr hashObject,uint hashObjectLength,byte[] secret,uint secretLength,uint flags);
        [DllImport("bcrypt.dll")]static extern int BCryptHashData(IntPtr hash,IntPtr input,uint count,uint flags);
        [DllImport("bcrypt.dll")]static extern int BCryptFinishHash(IntPtr hash,byte[] output,uint count,uint flags);
        [DllImport("bcrypt.dll")]static extern int BCryptDestroyHash(IntPtr hash);
        [DllImport("bcrypt.dll",CharSet=CharSet.Unicode)]static extern int BCryptSetProperty(IntPtr handle,string property,byte[] input,uint count,uint flags);
        [DllImport("bcrypt.dll")]static extern int BCryptGenerateSymmetricKey(IntPtr algorithm,out IntPtr key,IntPtr keyObject,uint keyObjectLength,byte[] secret,uint secretLength,uint flags);
        [DllImport("bcrypt.dll")]static extern int BCryptDecrypt(IntPtr key,IntPtr input,uint inputCount,IntPtr padding,[In,Out]byte[] iv,uint ivCount,IntPtr output,uint outputCount,out uint resultCount,uint flags);
        [DllImport("bcrypt.dll")]static extern int BCryptDestroyKey(IntPtr key);
        sealed class NativeHash : HashAlgorithm
        {
            IntPtr algorithm,hash;readonly byte[] secret;
            internal NativeHash(byte[] key)
            {
                secret=key==null?null:(byte[])key.Clone();HashSizeValue=256;
                try{Check(BCryptOpenAlgorithmProvider(out algorithm,"SHA256",null,key==null?0u:8u));Initialize();}
                catch{Dispose();throw;}
            }
            public override void Initialize()
            {
                if(hash!=IntPtr.Zero){BCryptDestroyHash(hash);hash=IntPtr.Zero;}
                // NULL object buffer asks CNG to allocate and release it with the
                // hash handle (supported on all Windows versions supported by Unity).
                Check(BCryptCreateHash(algorithm,out hash,IntPtr.Zero,0,secret,(uint)(secret?.Length??0),0));
            }
            protected override void HashCore(byte[] array,int offset,int count)
            {
                if(count==0)return;var pin=GCHandle.Alloc(array,GCHandleType.Pinned);
                try{Check(BCryptHashData(hash,IntPtr.Add(pin.AddrOfPinnedObject(),offset),(uint)count,0));}finally{pin.Free();}
            }
            protected override byte[] HashFinal(){byte[] result=new byte[32];Check(BCryptFinishHash(hash,result,32,0));return result;}
            protected override void Dispose(bool disposing)
            {
                if(hash!=IntPtr.Zero){BCryptDestroyHash(hash);hash=IntPtr.Zero;}
                if(algorithm!=IntPtr.Zero){BCryptCloseAlgorithmProvider(algorithm,0);algorithm=IntPtr.Zero;}
                if(secret!=null)Array.Clear(secret,0,secret.Length);base.Dispose(disposing);
            }
        }
        sealed class NativeAes : Aes
        {
            public override ICryptoTransform CreateDecryptor(byte[] key,byte[] iv)
            {
                if(Mode!=CipherMode.CBC||Padding!=PaddingMode.PKCS7)throw new NotSupportedException("Resource AES requires CBC/PKCS7");
                return new NativeDecryptor(key,iv);
            }
            public override ICryptoTransform CreateEncryptor(byte[] key,byte[] iv)=>throw new NotSupportedException("Resource reader never encrypts");
            public override void GenerateIV(){IVValue=new byte[16];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(IVValue);}
            public override void GenerateKey(){KeyValue=new byte[KeySize/8];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(KeyValue);}
        }
        sealed class NativeDecryptor : ICryptoTransform
        {
            IntPtr algorithm,key;byte[] iv,pending=new byte[16],work=new byte[65552];int pendingCount;bool finished;
            internal NativeDecryptor(byte[] secret,byte[] vector)
            {
                if(secret==null||secret.Length!=32||vector==null||vector.Length!=16)throw new CryptographicException("Invalid AES key or IV size");
                iv=(byte[])vector.Clone();
                try
                {
                    Check(BCryptOpenAlgorithmProvider(out algorithm,"AES",null,0));byte[] mode=Encoding.Unicode.GetBytes("ChainingModeCBC\0");
                    Check(BCryptSetProperty(algorithm,"ChainingMode",mode,(uint)mode.Length,0));
                    // CNG owns its key object allocation and destroys it with key.
                    Check(BCryptGenerateSymmetricKey(algorithm,out key,IntPtr.Zero,0,secret,(uint)secret.Length,0));
                }
                catch{Dispose();throw;}
            }
            public int InputBlockSize=>16;public int OutputBlockSize=>16;public bool CanTransformMultipleBlocks=>true;public bool CanReuseTransform=>false;
            void Combine(byte[] input,int offset,int count)
            {
                if(finished||key==IntPtr.Zero)throw new ObjectDisposedException(nameof(NativeDecryptor));
                if(input==null||offset<0||count<0||offset>input.Length-count||count%16!=0)throw new CryptographicException("Invalid AES ciphertext blocks");
                if(work.Length<count+pendingCount)work=new byte[count+pendingCount];
                Buffer.BlockCopy(pending,0,work,0,pendingCount);Buffer.BlockCopy(input,offset,work,pendingCount,count);
            }
            void Decrypt(int count,byte[] output,int offset)
            {
                if(count==0)return;
                var inputPin=GCHandle.Alloc(work,GCHandleType.Pinned);GCHandle outputPin=default(GCHandle);
                try
                {
                    outputPin=GCHandle.Alloc(output,GCHandleType.Pinned);uint written;Check(BCryptDecrypt(key,inputPin.AddrOfPinnedObject(),(uint)count,IntPtr.Zero,iv,16,IntPtr.Add(outputPin.AddrOfPinnedObject(),offset),(uint)(output.Length-offset),out written,0));
                    if(written!=count)throw new CryptographicException("Unexpected CNG output length");
                }
                finally{inputPin.Free();if(outputPin.IsAllocated)outputPin.Free();}
            }
            public int TransformBlock(byte[] input,int offset,int count,byte[] output,int outputOffset)
            {
                Combine(input,offset,count);int total=count+pendingCount,deliver=Math.Max(0,total-16);
                if(output==null||outputOffset<0||outputOffset>output.Length-deliver)throw new ArgumentException("Invalid AES output buffer");
                Decrypt(deliver,output,outputOffset);pendingCount=total-deliver;
                if(pendingCount>0)Buffer.BlockCopy(work,deliver,pending,0,pendingCount);return deliver;
            }
            public byte[] TransformFinalBlock(byte[] input,int offset,int count)
            {
                Combine(input,offset,count);int total=count+pendingCount;finished=true;
                if(total==0)throw new CryptographicException("Missing AES padding block");
                byte[] plain=new byte[total];Decrypt(total,plain,0);int pad=plain[total-1];int error=pad<1||pad>16?1:0;
                for(int i=1;i<=16;i++)if(i<=pad)error|=plain[total-i]^pad;
                if(error!=0){Array.Clear(plain,0,plain.Length);throw new CryptographicException("Invalid PKCS7 padding");}
                byte[] result=new byte[total-pad];Buffer.BlockCopy(plain,0,result,0,result.Length);Array.Clear(plain,0,plain.Length);return result;
            }
            public void Dispose()
            {
                if(key!=IntPtr.Zero){BCryptDestroyKey(key);key=IntPtr.Zero;}
                if(algorithm!=IntPtr.Zero){BCryptCloseAlgorithmProvider(algorithm,0);algorithm=IntPtr.Zero;}
                if(iv!=null)Array.Clear(iv,0,iv.Length);Array.Clear(pending,0,pending.Length);Array.Clear(work,0,work.Length);finished=true;
            }
        }
    }
}
