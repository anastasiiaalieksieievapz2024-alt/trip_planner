using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace TripPlanner.Avalonia.ViewModels;

public sealed record EditorChoice(string Value, string Label);

public partial class EditorField : ViewModelBase
{
    internal EditorField(string key, string label, string? value, bool required, int maxLength,
        IReadOnlyList<EditorChoice>? options = null, bool isFile = false)
    {
        Key = key;
        Label = label;
        Value = value;
        Required = required;
        MaxLength = maxLength;
        Options = options;
        IsFile = isFile;
        SelectedOption = options?.FirstOrDefault(option => option.Value == value) ?? options?.FirstOrDefault();
    }

    internal string Key { get; }
    internal bool Required { get; }
    public string Label { get; }
    public int MaxLength { get; }
    public IReadOnlyList<EditorChoice>? Options { get; }
    public bool IsFile { get; }
    public bool HasOptions => Options is not null;
    public bool IsText => !IsFile && !HasOptions;
    public bool IsMultiline => IsText && MaxLength >= 1000;
    internal byte[]? FileContent { get; set; }
    internal bool RemoveFile { get; set; }

    [ObservableProperty]
    public partial string? Value { get; set; }

    [ObservableProperty]
    public partial EditorChoice? SelectedOption { get; set; }

    internal string? Read() => (HasOptions ? SelectedOption?.Value : Value)?.Trim();
}

public partial class EditorViewModel(string title, IReadOnlyList<EditorField> fields,
    Func<EditorViewModel, string?>? validate = null, string? message = null) : ViewModelBase
{
    public string Title { get; } = title;
    public IReadOnlyList<EditorField> Fields { get; } = fields;
    public string? Message { get; } = message;
    public bool CanSubmit => Fields.Count > 0 || Message is not null;

    internal event Action<bool>? CloseRequested;

    [RelayCommand(CanExecute = nameof(CanSubmit))]
    private void Submit()
    {
        if (Validate())
        {
            CloseRequested?.Invoke(true);
        }
    }

    [RelayCommand]
    private void Cancel() => CloseRequested?.Invoke(false);

    [ObservableProperty]
    public partial string? Error { get; set; }

    internal EditorField Field(string key) => Fields.Single(field => field.Key == key);
    internal string Text(string key) => Field(key).Read() ?? "";
    internal string? Optional(string key) => Text(key) is { Length: > 0 } value ? value : null;
    internal int Integer(string key) => int.Parse(Text(key), CultureInfo.InvariantCulture);
    internal bool True(string key) => Text(key) == "true";

    internal decimal? Decimal(string key) => decimal.TryParse(Text(key).Replace(',', '.'),
        NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) ? value : null;

    internal DateOnly? Date(string key) => DateOnly.TryParseExact(Text(key), "yyyy-MM-dd", CultureInfo.InvariantCulture,
        DateTimeStyles.None, out var value) ? value : null;

    internal DateTime? Time(string key) => DateTime.TryParseExact(Text(key), "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture,
        DateTimeStyles.None, out var value) ? value : null;

    internal bool Validate()
    {
        var invalid = Fields.FirstOrDefault(field => field.Required && string.IsNullOrWhiteSpace(field.Read()));
        var tooLong = Fields.FirstOrDefault(field => field.IsText && field.Read()?.Length > field.MaxLength);
        Error = invalid is not null ? $"Заповніть поле «{invalid.Label}»."
            : tooLong is not null ? $"Поле «{tooLong.Label}» має містити до {tooLong.MaxLength} символів."
            : validate?.Invoke(this);
        return Error is null;
    }

    internal static EditorField Input(string key, string label, string? value = null, bool required = false, int max = 200) =>
        new(key, label, value, required, max);

    internal static EditorField Select(string key, string label, string? value, params EditorChoice[] choices) =>
        new(key, label, value, choices.All(choice => choice.Value.Length > 0), 0, choices);

    internal static EditorField Flag(string key, string label, bool value) =>
        Select(key, label, value ? "true" : "false", new("false", "Ні"), new("true", "Так"));

    internal static EditorField Attachment(string? current) => new("file", "Вкладення", current, false, 255, isFile: true);
}
