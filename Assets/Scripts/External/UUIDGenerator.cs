using System;
using System.IO;
using System.Runtime.Serialization.Formatters.Binary;
using System.Security.Cryptography;
using System.Text;

public static class UuidGenerator
{
    public static Guid GenerateUuid(params object[] inputs)
    {
        if (inputs == null || inputs.Length == 0)
        {
            throw new ArgumentException("At least one input parameter is required", nameof(inputs));
        }

        using (var memoryStream = new MemoryStream())
        {
            // Serialize each input object into the stream
            foreach (var input in inputs)
            {
                if (input == null)
                {
                    // Handle null by writing a special marker
                    memoryStream.WriteByte(0);
                    continue;
                }

                byte[] objectBytes = ObjectToBytes(input);
                memoryStream.Write(objectBytes, 0, objectBytes.Length);
            }

            // Get all bytes from the stream
            byte[] combinedBytes = memoryStream.ToArray();

            // Hash the combined bytes to get a deterministic result
            using (var md5 = MD5.Create())
            {
                byte[] hash = md5.ComputeHash(combinedBytes);

                // Set version bits (version 3 - Name-based MD5)
                hash[6] = (byte)((hash[6] & 0x0F) | 0x30);
                // Set variant bits (RFC 4122)
                hash[8] = (byte)((hash[8] & 0x3F) | 0x80);

                return new Guid(hash);
            }
        }
    }

    private static byte[] ObjectToBytes(object obj)
    {
        if (obj == null)
            return new byte[] { 0 };

        // Handle common types efficiently
        switch (obj)
        {
            case int intValue:
                return BitConverter.GetBytes(intValue);
            case long longValue:
                return BitConverter.GetBytes(longValue);
            case double doubleValue:
                return BitConverter.GetBytes(doubleValue);
            case float floatValue:
                return BitConverter.GetBytes(floatValue);
            case bool boolValue:
                return BitConverter.GetBytes(boolValue);
            case DateTime dateTimeValue:
                return BitConverter.GetBytes(dateTimeValue.Ticks);
            case string stringValue:
                return Encoding.UTF8.GetBytes(stringValue);
            case Guid guidValue:
                return guidValue.ToByteArray();
            case byte[] byteArray:
                return byteArray;
            default:
                // For complex objects, use JSON serialization (requires System.Text.Json)
                return Encoding.UTF8.GetBytes(obj.ToString());
        }
    }
}