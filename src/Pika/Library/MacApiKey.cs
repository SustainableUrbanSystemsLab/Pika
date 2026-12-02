using System;
using System.Runtime.InteropServices;
using System.Text;
namespace PlugInSolar {
// macOS Keychain only. No key in process arguments, GH serialization or library JSON.
public static class MacApiKey {
 const string Security="/System/Library/Frameworks/Security.framework/Security";
 static readonly byte[] service=Encoding.UTF8.GetBytes("Pika.EIA.API"),account=Encoding.UTF8.GetBytes(Environment.UserName);
 [DllImport(Security)] static extern int SecKeychainFindGenericPassword(IntPtr keychain,uint serviceLength,byte[] serviceName,uint accountLength,byte[] accountName,out uint length,out IntPtr data,out IntPtr item);
 [DllImport(Security)] static extern int SecKeychainItemFreeContent(IntPtr attr,IntPtr data);
 [DllImport(Security)] static extern int SecKeychainItemModifyAttributesAndData(IntPtr item,IntPtr attrs,uint length,byte[] data);
 [DllImport(Security)] static extern int SecKeychainAddGenericPassword(IntPtr chain,uint sl,byte[] sn,uint al,byte[] an,uint length,byte[] data,out IntPtr item);
 [DllImport(Security)] static extern int SecKeychainItemDelete(IntPtr item);
 [DllImport("/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation")] static extern void CFRelease(IntPtr value);
 static int Find(out uint length,out IntPtr data,out IntPtr item){if(!OperatingSystem.IsMacOS())throw new PlatformNotSupportedException("This release stores API keys in macOS Keychain.");return SecKeychainFindGenericPassword(IntPtr.Zero,(uint)service.Length,service,(uint)account.Length,account,out length,out data,out item);}
 public static string Read(){uint n;IntPtr data,item;int status=Find(out n,out data,out item);if(status==-25300)return "";if(status!=0)throw new InvalidOperationException("Keychain access was not granted. You may enter a key for this update only.");try{var b=new byte[n];Marshal.Copy(data,b,0,(int)n);return Encoding.UTF8.GetString(b);}finally{SecKeychainItemFreeContent(IntPtr.Zero,data);if(item!=IntPtr.Zero)CFRelease(item);}}
 public static void Save(string value){if(string.IsNullOrWhiteSpace(value))throw new ArgumentException("Enter an API key first.");uint n;IntPtr data,item;int status=Find(out n,out data,out item);var bytes=Encoding.UTF8.GetBytes(value.Trim());try{if(status==0){SecKeychainItemFreeContent(IntPtr.Zero,data);status=SecKeychainItemModifyAttributesAndData(item,IntPtr.Zero,(uint)bytes.Length,bytes);}else if(status==-25300)status=SecKeychainAddGenericPassword(IntPtr.Zero,(uint)service.Length,service,(uint)account.Length,account,(uint)bytes.Length,bytes,out item);if(status!=0)throw new InvalidOperationException("Unable to save the key in macOS Keychain.");}finally{Array.Clear(bytes,0,bytes.Length);if(item!=IntPtr.Zero)CFRelease(item);}}
}
}
