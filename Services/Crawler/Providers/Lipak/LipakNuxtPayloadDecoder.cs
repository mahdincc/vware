using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Crawler.Providers.Lipak
{
    public sealed class LipakNuxtPayload
    {
        public LipakNuxtPayload(JArray root)
        {
            Root = root ?? throw new ArgumentNullException(nameof(root));
            Resolver = new LipakNuxtNodeResolver(root);
        }

        public JArray Root { get; }
        public LipakNuxtNodeResolver Resolver { get; }
    }

    public sealed class LipakVariantGraph
    {
        public required JObject Container { get; init; }
        public required JObject ProductState { get; init; }
        public required JArray Variants { get; init; }
        public JArray? AvailableVariants { get; init; }
        public JObject? CurrentVariant { get; init; }
    }

    public static class LipakNuxtPayloadDecoder
    {
        public static bool TryDecode(string json, out LipakNuxtPayload payload, out string? error)
        {
            payload = null!;
            error = null;
            if (string.IsNullOrWhiteSpace(json))
            {
                error = "Empty payload.";
                return false;
            }

            try
            {
                var root = JArray.Parse(json);
                payload = new LipakNuxtPayload(root);
                return true;
            }
            catch (JsonException ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static LipakVariantGraph? FindVariantGraph(LipakNuxtPayload payload)
        {
            if (payload == null)
            {
                return null;
            }

            for (var i = 0; i < payload.Root.Count; i++)
            {
                if (payload.Root[i] is not JObject obj)
                {
                    continue;
                }

                if (!obj.ContainsKey("productState") || !obj.ContainsKey("availableLpvs"))
                {
                    continue;
                }

                var resolved = payload.Resolver.ResolveIndex(i) as JObject;
                if (resolved == null)
                {
                    continue;
                }

                if (resolved["productState"] is not JObject productState)
                {
                    continue;
                }

                var variants = productState["lpv"] as JArray ?? resolved["availableLpvs"] as JArray;
                if (variants == null)
                {
                    continue;
                }

                return new LipakVariantGraph
                {
                    Container = resolved,
                    ProductState = productState,
                    Variants = variants,
                    AvailableVariants = resolved["availableLpvs"] as JArray,
                    CurrentVariant = resolved["currentLPV"] as JObject
                };
            }

            for (var i = 0; i < payload.Root.Count; i++)
            {
                if (payload.Root[i] is not JObject obj)
                {
                    continue;
                }

                if (!obj.ContainsKey("productState"))
                {
                    continue;
                }

                var resolved = payload.Resolver.ResolveIndex(i) as JObject;
                if (resolved == null)
                {
                    continue;
                }

                if (resolved["productState"] is not JObject productState)
                {
                    continue;
                }

                var variants = productState["lpv"] as JArray ?? resolved["availableLpvs"] as JArray;
                if (variants == null)
                {
                    continue;
                }

                return new LipakVariantGraph
                {
                    Container = resolved,
                    ProductState = productState,
                    Variants = variants,
                    AvailableVariants = resolved["availableLpvs"] as JArray,
                    CurrentVariant = resolved["currentLPV"] as JObject
                };
            }

            return null;
        }

        public static JArray? FindProductsList(LipakNuxtPayload payload)
        {
            if (payload == null)
            {
                return null;
            }

            JArray? best = null;
            var bestCount = 0;

            for (var i = 0; i < payload.Root.Count; i++)
            {
                if (payload.Root[i] is not JArray array)
                {
                    continue;
                }

                var resolved = payload.Resolver.ResolveIndex(i) as JArray;
                if (resolved == null)
                {
                    continue;
                }

                var count = resolved.Count(item => item is JObject obj && HasProductKeys(obj));
                if (count > bestCount)
                {
                    bestCount = count;
                    best = resolved;
                }
            }

            return bestCount > 0 ? best : null;
        }

        private static bool HasProductKeys(JObject obj)
        {
            return obj.ContainsKey("slug") && obj.ContainsKey("lpId");
        }
    }

    public sealed class LipakNuxtNodeResolver
    {
        private readonly JArray _root;
        private readonly Dictionary<int, JToken> _resolved = new();

        public LipakNuxtNodeResolver(JArray root)
        {
            _root = root ?? throw new ArgumentNullException(nameof(root));
        }

        public JToken ResolveValue(JToken token)
        {
            if (token == null)
            {
                return JValue.CreateNull();
            }

            if (token.Type == JTokenType.Integer)
            {
                var idx = token.Value<int>();
                return ResolveIndex(idx);
            }

            if (token is JArray array && IsReferenceArray(array, out var refIndex))
            {
                return ResolveIndex(refIndex);
            }

            if (token is JObject obj)
            {
                var resolved = new JObject();
                foreach (var prop in obj.Properties())
                {
                    resolved[prop.Name] = ResolveValue(prop.Value);
                }
                return resolved;
            }

            if (token is JArray list)
            {
                var resolved = new JArray();
                foreach (var item in list)
                {
                    resolved.Add(ResolveValue(item));
                }
                return resolved;
            }

            return token.DeepClone();
        }

        public JToken ResolveIndex(int index)
        {
            if (index < 0 || index >= _root.Count)
            {
                return new JValue(index);
            }

            if (_resolved.TryGetValue(index, out var cached))
            {
                return cached;
            }

            var raw = _root[index];
            if (raw is JArray refArray && IsReferenceArray(refArray, out var refIndex))
            {
                var resolvedRef = ResolveIndex(refIndex);
                _resolved[index] = resolvedRef;
                return resolvedRef;
            }

            if (raw is JValue)
            {
                var literal = raw.DeepClone();
                _resolved[index] = literal;
                return literal;
            }

            if (raw is JObject obj)
            {
                var resolvedObj = new JObject();
                _resolved[index] = resolvedObj;
                foreach (var prop in obj.Properties())
                {
                    resolvedObj[prop.Name] = ResolveValue(prop.Value);
                }
                return resolvedObj;
            }

            if (raw is JArray array)
            {
                var resolvedArray = new JArray();
                _resolved[index] = resolvedArray;
                foreach (var item in array)
                {
                    resolvedArray.Add(ResolveValue(item));
                }
                return resolvedArray;
            }

            var fallback = raw.DeepClone();
            _resolved[index] = fallback;
            return fallback;
        }

        private static bool IsReferenceArray(JArray array, out int index)
        {
            index = -1;
            if (array.Count != 2)
            {
                return false;
            }

            if (array[0].Type != JTokenType.String || array[1].Type != JTokenType.Integer)
            {
                return false;
            }

            var marker = array[0].Value<string>() ?? string.Empty;
            if (!string.Equals(marker, "Ref", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(marker, "Reactive", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            index = array[1].Value<int>();
            return true;
        }
    }
}
