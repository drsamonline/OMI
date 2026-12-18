using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Omi.Core.Configuration;
using Omi.Core.Services;

namespace Omi.Gui.ViewModels;

/// <summary>
/// ViewModel for inspecting, editing, and saving named OMI presets as JSON.
/// </summary>
public sealed partial class PresetsViewModel : ObservableObject
{
    private readonly UserPresetStore _store = new();

    [ObservableProperty]
    private PresetInfo _selectedPreset;

    [ObservableProperty]
    private string _customPresetName = "my-custom-preset";

    [ObservableProperty]
    private string _previewXml = string.Empty;

    [ObservableProperty]
    private string _statusMessage = "Select a built-in preset or save your configuration as JSON.";

    public PresetsViewModel()
    {
        Presets = new ObservableCollection<PresetInfo>(PresetService.ListPresets());
        SavedPresetNames = new ObservableCollection<string>(_store.ListNames());
        _selectedPreset = Presets[0];
        RefreshPreview();
    }

    public ObservableCollection<PresetInfo> Presets { get; }
    public ObservableCollection<string> SavedPresetNames { get; }

    partial void OnSelectedPresetChanged(PresetInfo value) => RefreshPreview();

    [RelayCommand]
    private void RefreshPreview()
    {
        ConfigurationModel model = PresetService.Expand(SelectedPreset.Name);
        PreviewXml = OdtXmlSerializer.Serialize(model);
    }

    [RelayCommand]
    private async Task SaveAsJsonAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(CustomPresetName))
        {
            StatusMessage = "Enter a preset name before saving.";
            return;
        }

        ConfigurationModel model = OdtXmlSerializer.Deserialize(PreviewXml);
        string savedPath = await _store.SaveAsync(CustomPresetName, model, cancellationToken);
        SavedPresetNames.Clear();
        foreach (string name in _store.ListNames())
        {
            SavedPresetNames.Add(name);
        }

        StatusMessage = $"Saved JSON preset to '{savedPath}'.";
    }
}
