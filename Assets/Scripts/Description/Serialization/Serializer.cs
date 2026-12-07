using System;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace DLS.Description
{
	public static class Serializer
	{
		public static Action<string> ErrorLogger;

		public static string SerializeAppSettings(AppSettings settings) => Serialize(settings);
		public static string SerializeChipDescription(ChipDescription description) => Serialize(description);
		public static string SerializeProjectDescription(ProjectDescription description) => Serialize(description);

		public static AppSettings DeserializeAppSettings(string settingsString) => Deserialize<AppSettings>(settingsString);
		public static ChipDescription DeserializeChipDescription(string serializedDescription) => Deserialize<ChipDescription>(serializedDescription);
		public static ProjectDescription DeserializeProjectDescription(string serializedDescription) => Deserialize<ProjectDescription>(serializedDescription);

		static JsonSerializerSettings CreateSerializationSettings()
		{
			JsonSerializerSettings settings = new JsonSerializerSettings();
			settings.Converters.Add(new Vector2Converter());
			settings.Converters.Add(new ColorConverter());
			settings.Converters.Add(new DateTimeConverter());
			return settings;
		}

		static string Serialize(object obj)
		{
			using StringWriter stringWriter = new StringWriter();
			using CustomJsonTextWriter writer = new CustomJsonTextWriter(stringWriter);
			writer.Formatting = Formatting.Indented;
			writer.Indentation = 2;
			writer.IndentChar = ' ';

			JsonSerializer serializer = JsonSerializer.Create(CreateSerializationSettings());
			serializer.Serialize(writer, obj);

			return stringWriter.ToString();
		}

		static T Deserialize<T>(string s)
		{
			try
			{
				return JsonConvert.DeserializeObject<T>(s, CreateSerializationSettings());
			}
			catch (JsonException e)
			{
				LogError(e.ToString());
				return default;
			}
		}

		static void LogError(string message)
		{
			if (ErrorLogger != null)
			{
				ErrorLogger(message);
				return;
			}

			Console.Error.WriteLine(message);
		}

		class Vector2Converter : JsonConverter<DlsVector2>
		{
			public override void WriteJson(JsonWriter writer, DlsVector2 value, JsonSerializer serializer)
			{
				const int digitCount = 5;
				writer.WriteStartObject();

				writer.WritePropertyName("x");
				writer.WriteValue(Math.Round(value.x, digitCount));

				writer.WritePropertyName("y");
				writer.WriteValue(Math.Round(value.y, digitCount));

				writer.WriteEndObject();
			}

			public override DlsVector2 ReadJson(JsonReader reader, Type objectType, DlsVector2 existingValue, bool hasExistingValue, JsonSerializer serializer)
			{
				JObject obj = JObject.Load(reader);
				return new DlsVector2((float)obj["x"], (float)obj["y"]);
			}
		}

		class ColorConverter : JsonConverter<DlsColor>
		{
			public override void WriteJson(JsonWriter writer, DlsColor value, JsonSerializer serializer)
			{
				JObject obj = new JObject
				{
					{ "r", value.r },
					{ "g", value.g },
					{ "b", value.b },
					{ "a", 1 }
				};
				obj.WriteTo(writer);
			}

			public override DlsColor ReadJson(JsonReader reader, Type objectType, DlsColor existingValue, bool hasExistingValue, JsonSerializer serializer)
			{
				JObject obj = JObject.Load(reader);
				DlsColor col = new DlsColor((float)obj["r"], (float)obj["g"], (float)obj["b"], (float)obj["a"]);
				return col;
			}
		}

		public class DateTimeConverter : JsonConverter<DateTime>
		{
			const string DateFormat = "yyyy-MM-ddTHH:mm:ss.fffK"; // ISO 8601

			public override void WriteJson(JsonWriter writer, DateTime value, JsonSerializer serializer)
			{
				string formattedDate = value.ToString(DateFormat, CultureInfo.InvariantCulture);
				writer.WriteValue(formattedDate);
			}

			public override DateTime ReadJson(JsonReader reader, Type objectType, DateTime existingValue, bool hasExistingValue, JsonSerializer serializer) => (DateTime)reader.Value;
		}

		class CustomJsonTextWriter : JsonTextWriter
		{
			int arrayDepth;

			public CustomJsonTextWriter(TextWriter textWriter) : base(textWriter)
			{
			}

			public override void WriteStartArray()
			{
				arrayDepth++;
				base.WriteStartArray();
			}

			public override void WriteEndArray()
			{
				base.WriteEndArray();
				arrayDepth--;
			}

			protected override void WriteIndent()
			{
				// Skip indenting within nested arrays
				if (arrayDepth > 1) return;

				base.WriteIndent();
			}

			protected override void WriteIndentSpace()
			{
				// Don't add extra spaces in arrays
				if (arrayDepth > 0) return;

				base.WriteIndentSpace();
			}
		}
	}
}
