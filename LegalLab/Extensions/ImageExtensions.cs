using System.IO;
using System.Windows.Media.Imaging;

namespace LegalLab.Extensions
{
	/// <summary>
	/// Static class with image extensions.
	/// </summary>
	public static class ImageExtensions
	{
		/// <summary>
		/// Decodes an image. It can be decoded by any thread, and be shown by the GUI thread.
		/// </summary>
		/// <param name="EncodedImage">Encoded image, for instance the contents of a PNG file.</param>
		/// <param name="Width">Width of the decoded image, in pixels, or 0 to use the width of the encoded image. If an image is
		/// shown much smaller than it is, less memory is used, and it is shown faster.</param>
		/// <returns>Decoded image</returns>
		public static BitmapImage ToBitmapImage(this byte[] EncodedImage, int Width = 0)
		{
			BitmapImage Result = new();

			using (MemoryStream ms = new(EncodedImage))
			{
				Result.BeginInit();
				Result.CacheOption = BitmapCacheOption.OnLoad;
				Result.DecodePixelWidth = Width;
				Result.StreamSource = ms;
				Result.EndInit();
			}

			Result.Freeze();

			return Result;
		}
	}
}
