using System.Xml;
using FastXml.Mapping;

namespace FastXml.Generation;

internal sealed partial class RuntimeSerializer<T>
{
    private sealed partial class TypedSlot<TValue>
    {
        private readonly EnumTokens? _tokens;

        /// <summary>Parses common element values directly from the shared reader's bounded character buffer.</summary>
        private TValue ReadScalarValue(XmlReader reader) => Member.Scalar switch
        {
            ScalarKind.Boolean => (TValue)(object)_owner.ReadBoolean(reader),
            ScalarKind.SByte => (TValue)(object)_owner.ReadNumber<sbyte>(reader),
            ScalarKind.Byte => (TValue)(object)_owner.ReadNumber<byte>(reader),
            ScalarKind.Int16 => (TValue)(object)_owner.ReadNumber<short>(reader),
            ScalarKind.UInt16 => (TValue)(object)_owner.ReadNumber<ushort>(reader),
            ScalarKind.Int32 => (TValue)(object)_owner.ReadNumber<int>(reader),
            ScalarKind.UInt32 => (TValue)(object)_owner.ReadNumber<uint>(reader),
            ScalarKind.Int64 => (TValue)(object)_owner.ReadNumber<long>(reader),
            ScalarKind.UInt64 => (TValue)(object)_owner.ReadNumber<ulong>(reader),
            ScalarKind.Decimal => (TValue)(object)_owner.ReadNumber<decimal>(reader),
            _ => Parse(_owner.ReadScalar(reader))
        };

        /// <summary>Converts a complete scalar token, including attributes and inline text.</summary>
        private TValue Parse(string text) => Member.Scalar switch
        {
            ScalarKind.String => (TValue)(object)text,
            ScalarKind.Boolean => (TValue)(object)XmlConvert.ToBoolean(text),
            ScalarKind.SByte => (TValue)(object)XmlConvert.ToSByte(text),
            ScalarKind.Byte => (TValue)(object)XmlConvert.ToByte(text),
            ScalarKind.Int16 => (TValue)(object)XmlConvert.ToInt16(text),
            ScalarKind.UInt16 => (TValue)(object)XmlConvert.ToUInt16(text),
            ScalarKind.Int32 => (TValue)(object)XmlConvert.ToInt32(text),
            ScalarKind.UInt32 => (TValue)(object)XmlConvert.ToUInt32(text),
            ScalarKind.Int64 => (TValue)(object)XmlConvert.ToInt64(text),
            ScalarKind.UInt64 => (TValue)(object)XmlConvert.ToUInt64(text),
            ScalarKind.Decimal => (TValue)(object)XmlConvert.ToDecimal(text),
            ScalarKind.Single => (TValue)(object)XmlConvert.ToSingle(text),
            ScalarKind.Double => (TValue)(object)XmlConvert.ToDouble(text),
            ScalarKind.Guid => (TValue)(object)Guid.ParseExact(text, "D"),
            ScalarKind.DateTime => (TValue)(object)XmlConvert.ToDateTime(text, XmlDateTimeSerializationMode.RoundtripKind),
            ScalarKind.DateTimeOffset => (TValue)(object)ParseOffset(text),
            ScalarKind.Binary => (TValue)(object)Convert.FromBase64String(text),
            ScalarKind.Enum => (TValue)_tokens!.Parse(text),
            _ => throw new InvalidOperationException()
        };

        /// <summary>Uses the writer's typed UTF-8 formatting for numbers and XML lexical forms for other values.</summary>
        private void WriteScalar(ref FastXmlWriter writer, TValue value)
        {
            switch (Member.Scalar)
            {
                case ScalarKind.SByte: WriteFormatted(ref writer, (sbyte)(object)value!); return;
                case ScalarKind.Byte: WriteFormatted(ref writer, (byte)(object)value!); return;
                case ScalarKind.Int16: WriteFormatted(ref writer, (short)(object)value!); return;
                case ScalarKind.UInt16: WriteFormatted(ref writer, (ushort)(object)value!); return;
                case ScalarKind.Int32: WriteFormatted(ref writer, (int)(object)value!); return;
                case ScalarKind.UInt32: WriteFormatted(ref writer, (uint)(object)value!); return;
                case ScalarKind.Int64: WriteFormatted(ref writer, (long)(object)value!); return;
                case ScalarKind.UInt64: WriteFormatted(ref writer, (ulong)(object)value!); return;
                case ScalarKind.Decimal: WriteFormatted(ref writer, (decimal)(object)value!); return;
                case ScalarKind.Single: WriteFormatted(ref writer, (float)(object)value!); return;
                case ScalarKind.Double: WriteFormatted(ref writer, (double)(object)value!); return;
                case ScalarKind.Guid: WriteFormatted(ref writer, (Guid)(object)value!); return;
            }

            string text = Member.Scalar switch
            {
                ScalarKind.String => (string)(object)value!,
                ScalarKind.Boolean => (bool)(object)value! ? "true" : "false",
                ScalarKind.DateTime => XmlConvert.ToString((DateTime)(object)value!, XmlDateTimeSerializationMode.RoundtripKind),
                ScalarKind.DateTimeOffset => XmlConvert.ToString((DateTimeOffset)(object)value!),
                ScalarKind.Binary => Convert.ToBase64String((byte[])(object)value!),
                ScalarKind.Enum => _tokens!.Format(value!),
                _ => throw new InvalidOperationException()
            };

            if (_attribute != null)
            {
                writer.WriteAttribute(_attribute, text);
            }
            else
            {
                writer.WriteText(text);
            }
        }

        /// <summary>Preserves typed formatting for both attributes and element content.</summary>
        private void WriteFormatted<TNumber>(ref FastXmlWriter writer, TNumber value) where TNumber : IUtf8SpanFormattable
        {
            if (_attribute != null)
            {
                writer.WriteAttribute(_attribute, value);
            }
            else
            {
                writer.WriteValue(value);
            }
        }
    }
}
