using System.Collections;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using Celeste.Mod.PulseAudioHelper.Core.Helpers;
using TerraFX.Interop;

namespace Celeste.Mod.PulseAudioHelper.Core.Structs;

public record Proplist : IReadOnlyDictionary<string, string> {
    private IReadOnlyDictionary<string, string> _dictionary;
    
    public Proplist(IReadOnlyDictionary<string, string> dictionary)
        => _dictionary = dictionary;

    public static unsafe Proplist FromRaw(nint proplist) {
        var dictionary = new Dictionary<string, string>();
        var state = (void*)null;

        while (true) {
            var nativeKey = Pulse.pa_proplist_iterate(proplist, &state);

            if (nativeKey == null)
                break;
            
            var nativeValue = Pulse.pa_proplist_gets(proplist, nativeKey);

            if (nativeValue == null)
                break;
            
            var key = StringHelper.FromCString(nativeKey);
            var value = StringHelper.FromCString(nativeValue);

            dictionary[key] = value;
        }
        
        return new Proplist(dictionary);
    }

    public IEnumerator<KeyValuePair<string, string>> GetEnumerator()
        => _dictionary.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator()
        => _dictionary.GetEnumerator();

    public int Count
        => _dictionary.Count;

    public bool ContainsKey(string key)
        => _dictionary.ContainsKey(key);

    public bool TryGetValue(string key, [MaybeNullWhen(false)] out string value)
        => _dictionary.TryGetValue(key, out value);

    public string this[string key]
        => _dictionary[key];

    public IEnumerable<string> Keys
        => _dictionary.Keys;

    public IEnumerable<string> Values
        => _dictionary.Values;
}