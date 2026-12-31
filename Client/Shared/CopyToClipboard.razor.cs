using Microsoft.AspNetCore.Components;
using Blazored.LocalStorage;
using Microsoft.JSInterop;
using BlazorApp.Client.Pages;
using BlazorApp.Client.Models;
using System;
using System.Collections.Generic;
using System.Net.Http.Json;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Blazored.LocalStorage.StorageOptions;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using BlazorApp.Client.Services;

namespace BlazorApp.Client.Shared
{
    public partial class CopyToClipboard : IDisposable
    {
        [Inject] public required ILocalStorageService LocalStorage { get; set; }
        [Inject] public required IJSRuntime JavascriptRuntime { get; set; }
        [Inject] public required HttpClient Http { get; set; }
        [Parameter] public int Rows { get; set; }
        [Inject] public required BlazorApp.Client.Services.OfflineStateService OfflineService { get; set; }
        [Inject] public required ClipboardService ClipboardService { get; set; }
        [Inject] public required NavigationManager NavigationManager { get; set; }

        private List<ToDoList> todos = new();
        private bool isOffline = false;
        private ElementReference DictationTextArea;
        public string Text { get; set; } = string.Empty;
        public string Result { get; set; } = string.Empty;
        private int selectedWordIndex = -1;
        private ElementReference CutLeftButton;
        private ElementReference RemoveWordButton;
        private bool focusWordActionAfterRender;
        private bool wordEditorExpanded = true;
        // Split on punctuation separators and camel/Pascal case boundaries while
        // keeping source positions intact so edits preserve the original spelling.
        private MatchCollection WordMatches => Regex.Matches(Text ?? string.Empty,
            @"[^\s_\-:@.]+?(?:(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])|(?=$|[\s_\-:@.]))");

        private async Task SelectWord(int index)
        {
            selectedWordIndex = index;
            focusWordActionAfterRender = true;
        }

        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (firstRender)
                await JavascriptRuntime.InvokeVoidAsync("focusElementById", "DictationBox");

            if (focusWordActionAfterRender)
            {
                focusWordActionAfterRender = false;
                if (selectedWordIndex == 0)
                    await RemoveWordButton.FocusAsync();
                else
                    await CutLeftButton.FocusAsync();
            }
        }

        private void ViewSnippets() => NavigationManager.NavigateTo("clipboard");

        private void ToggleWordEditor() => wordEditorExpanded = !wordEditorExpanded;

        private void CutLeft(int index)
        {
            var words = WordMatches;
            if (index < 0 || index >= words.Count) return;
            Text = Text[words[index].Index..].Trim();
            selectedWordIndex = -1;
        }

        private void CutRight(int index)
        {
            var words = WordMatches;
            if (index < 0 || index >= words.Count) return;
            Text = Text[..(words[index].Index + words[index].Length)].TrimEnd('_', '-', ':', '@', '.', ' ', '\t', '\r', '\n');
            selectedWordIndex = -1;
        }

        private void RemoveWord(int index)
        {
            var words = WordMatches;
            if (index < 0 || index >= words.Count) return;
            var word = words[index];
            // Remove the selected word with an adjacent punctuation separator so
            // common compound forms and addresses do not leave dangling marks.
            var removeEnd = word.Index + word.Length;
            if (removeEnd < Text.Length && IsWordSeparator(Text[removeEnd])) removeEnd++;
            else if (word.Index > 0 && IsWordSeparator(Text[word.Index - 1]))
            {
                Text = Text[..(word.Index - 1)] + Text[removeEnd..];
                Text = Regex.Replace(Text.Trim(), @"\s+", " ");
                selectedWordIndex = -1;
                return;
            }
            Text = Regex.Replace((Text[..word.Index] + Text[removeEnd..]).Trim(), @"\s+", " ");
            selectedWordIndex = -1;
        }

        private static bool IsWordSeparator(char value) => char.IsWhiteSpace(value) || value is '_' or '-' or ':' or '@' or '.';

        protected override void OnInitialized()
        {
            isOffline = OfflineService.IsOffline;
            OfflineService.StatusChanged += OnOfflineStatusChanged;
        }

        private void OnOfflineStatusChanged(bool status)
        {
            isOffline = status;
            InvokeAsync(StateHasChanged);
        }

        private async Task CopyTextToClipboard()
        {
            if (string.IsNullOrWhiteSpace(Text)) return;
            await JavascriptRuntime.InvokeVoidAsync("clipboardCopy.copyText", Text);
            await ClipboardService.AddAsync(Text, "dictation");
            Result = $"Copied Successfully at {DateTime.Now:hh:mm}";
        }

        private async Task ClearDictationAsync()
        {
            Text = string.Empty;
            Result = string.Empty;
            await JavascriptRuntime.InvokeVoidAsync("focusElementById", "DictationBox");
        }

        private async Task LoadData()
        {
            todos = await LocalStorage.GetItemAsync<List<ToDoList>>("todo") ?? new List<ToDoList>();
            if (todos.Count == 0 && !OfflineService.IsOffline)
            {
                try
                {
                    todos = await Http.GetFromJsonAsync<List<ToDoList>>("sample-data/todo.json") ?? new List<ToDoList>();
                }
                catch
                {
                    todos = new List<ToDoList>();
                }
            }
        }

        private async Task AddToDoAsync()
        {
            if (string.IsNullOrWhiteSpace(Text)) return;
            if (isOffline)
            {
                Result = "Saving locally (offline).";
            }
            await ClipboardService.AddAsync(Text, "dictation");
            Text = string.Empty;
            Result = "Saved to snippets.";
            await JavascriptRuntime.InvokeVoidAsync("focusElementById", "DictationBox");
        }

        public void Dispose()
        {
            OfflineService.StatusChanged -= OnOfflineStatusChanged;
        }
    }
}
