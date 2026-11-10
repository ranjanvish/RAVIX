param(
    [Parameter(Mandatory=$true)][string]$SourcePng,
    [Parameter(Mandatory=$true)][string]$OutputRoot
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
public static class RavixIconBuilder {
    public static void Build(string source, string root) {
        int[] sizes = {16,32,48,64,128,256};
        byte[][] images = new byte[sizes.Length][];
        using (Image original = Image.FromFile(source)) {
            for (int i = 0; i < sizes.Length; i++) {
                int size = sizes[i];
                using (Bitmap bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb)) {
                    using (Graphics graphics = Graphics.FromImage(bitmap)) {
                        graphics.Clear(Color.Transparent);
                        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        graphics.SmoothingMode = SmoothingMode.HighQuality;
                        graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        graphics.DrawImage(original, new Rectangle(0,0,size,size));
                    }
                    using (MemoryStream stream = new MemoryStream()) {
                        bitmap.Save(stream, ImageFormat.Png);
                        images[i] = stream.ToArray();
                    }
                    File.WriteAllBytes(Path.Combine(root, "icon" + size + ".png"), images[i]);
                }
            }
        }
        using (FileStream stream = File.Create(Path.Combine(root, "ravix.ico")))
        using (BinaryWriter writer = new BinaryWriter(stream)) {
            writer.Write((ushort)0); writer.Write((ushort)1); writer.Write((ushort)sizes.Length);
            int offset = 6 + 16*sizes.Length;
            for (int i = 0; i < sizes.Length; i++) {
                writer.Write((byte)(sizes[i] == 256 ? 0 : sizes[i]));
                writer.Write((byte)(sizes[i] == 256 ? 0 : sizes[i]));
                writer.Write((byte)0); writer.Write((byte)0);
                writer.Write((ushort)1); writer.Write((ushort)32);
                writer.Write((uint)images[i].Length);
                writer.Write((uint)offset);
                offset += images[i].Length;
            }
            foreach (byte[] image in images) writer.Write(image);
        }
    }
}
'@ -ReferencedAssemblies System.Drawing
New-Item -ItemType Directory -Path $OutputRoot -Force | Out-Null
[RavixIconBuilder]::Build((Resolve-Path -LiteralPath $SourcePng).Path, [IO.Path]::GetFullPath($OutputRoot))
