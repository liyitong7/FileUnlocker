# FileUnlocker
安装 .NET 8 SDK ：

https://dotnet.microsoft.com/zh-cn/download/dotnet/thank-you/sdk-8.0.428-windows-x64-installer

进行编译，生成exe

dotnet build -c Release

生成单文件exe，但系统仍然需要安装 .NET 8 Desktop Runtime

dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true

如果想连 .NET 运行时都打包进去（exe 约 150+ MB）：

dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true

管理员运行一次，安装右键菜单：

FileLocker.exe --install

卸载：

FileLocker.exe --uninstall

此程序由chatglm提供c#代码，经过net8编译后生成。 
