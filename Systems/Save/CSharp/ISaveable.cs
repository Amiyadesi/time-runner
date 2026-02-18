using Godot;
using System.Collections.Generic;

namespace SaveSystem;

public interface ISaveable
{
	string NodeUuid { get; }
	Dictionary<string, Variant> GetSaveData();
	void ApplySaveData(Dictionary<string, Variant> data);
}
