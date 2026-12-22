using System;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace UnityEngine
{
    /// <summary>
    /// Unity's rules, over System.Text.Json: public fields only, of types
    /// marked [Serializable] and not themselves [NonSerialized]; names match exactly; unknown names are
    /// ignored; a field the JSON leaves out keeps its initial value; broken
    /// JSON is an ArgumentException. Stricter than Unity in one way: a value
    /// of the wrong type is an error too.
    /// </summary>
    public static class JsonUtility
    {
        static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            IncludeFields = true,
            TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { KeepSerializedFields } },
        };

        public static string ToJson(object value) => JsonSerializer.Serialize(value, value.GetType(), Options);

        public static T FromJson<T>(string json)
        {
            if (string.IsNullOrEmpty(json))
                return default;
            try
            {
                return JsonSerializer.Deserialize<T>(json, Options);
            }
            catch (JsonException error)
            {
                throw new ArgumentException("JSON parse error: " + error.Message, error);
            }
        }

        static void KeepSerializedFields(JsonTypeInfo type)
        {
            for (int i = type.Properties.Count - 1; i >= 0; i--)
                if (!(type.Properties[i].AttributeProvider is FieldInfo field) || field.IsNotSerialized || !field.FieldType.IsSerializable)
                    type.Properties.RemoveAt(i);
        }
    }
}
