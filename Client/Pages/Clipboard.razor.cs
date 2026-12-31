using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Blazored.Toast.Services;
using BlazorApp.Client.Models;
using BlazorApp.Client.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace BlazorApp.Client.Pages
{
    public partial class ClipboardPage : ComponentBase, IDisposable
    {
        [Inject] public required ClipboardService ClipboardService { get; set; }
        [Inject] public required IJSRuntime JSRuntime { get; set; }
        [Inject] public required IToastService toastService { get; set; }

        protected List<ClipboardItem> items = new();
        protected string SearchTerm { get; set; } = string.Empty;
        private readonly HashSet<string> _revealedItemIds = new(StringComparer.Ordinal);

        protected override async Task OnInitializedAsync()
        {
            items = ClipboardService.GetAll();
            ClipboardService.OnChange += UpdateItems;
            await Task.CompletedTask;
        }

        private void UpdateItems()
        {
            items = ClipboardService.GetAll();
            InvokeAsync(StateHasChanged);
        }

        protected IEnumerable<ClipboardItem> FilteredItems =>
            string.IsNullOrWhiteSpace(SearchTerm)
                ? items
                : items.Where(i => (i.Content ?? string.Empty).IndexOf(SearchTerm ?? string.Empty, StringComparison.OrdinalIgnoreCase) >= 0);

        // Deliberately conservative: hide strings of at least 10 characters with
        // three or more character classes, plus long token-like strings.
        protected static bool IsPasswordLike(string? content)
        {
            if (string.IsNullOrWhiteSpace(content))
                return false;

            var value = content.Trim();
            if (value.Length < 10 || value.Any(char.IsWhiteSpace))
                return false;

            var characterClasses = 0;
            if (value.Any(char.IsLower)) characterClasses++;
            if (value.Any(char.IsUpper)) characterClasses++;
            if (value.Any(char.IsDigit)) characterClasses++;
            if (value.Any(c => !char.IsLetterOrDigit(c))) characterClasses++;

            return characterClasses >= 3 || (value.Length >= 24 && characterClasses >= 2);
        }

        protected bool IsRevealed(ClipboardItem item) => _revealedItemIds.Contains(item.Id);

        protected void ToggleReveal(ClipboardItem item)
        {
            if (!_revealedItemIds.Add(item.Id))
                _revealedItemIds.Remove(item.Id);
        }

        protected async Task CopyItemAsync(ClipboardItem item)
        {
            await JSRuntime.InvokeVoidAsync("clipboardCopy.copyText", item.Content);
            await ClipboardService.AddAsync(item.Content, "recopy");
            toastService.ShowSuccess($"Copied at {DateTime.Now:hh:mm}");
        }

        protected async Task TogglePin(ClipboardItem item) => await ClipboardService.TogglePinAsync(item.Id);
        protected async Task DeleteItem(ClipboardItem item)
        {
            _revealedItemIds.Remove(item.Id);
            await ClipboardService.RemoveAsync(item.Id);
        }

        protected string FormatDateTime(DateTime dt)
        {
            try
            {
                var local = dt.ToLocalTime();
                var span = DateTime.Now - local;
                if (span.TotalSeconds < 60) return "just now";
                if (span.TotalMinutes < 60) return $"{(int)span.TotalMinutes}m ago";
                if (span.TotalHours < 24) return $"{(int)span.TotalHours}h ago";
                if (span.TotalDays < 2) return $"Yesterday at {local:HH:mm}";
                return local.ToString("dd MMM yyyy HH:mm");
            }
            catch
            {
                return dt.ToString();
            }
        }

        public void Dispose()
        {
            ClipboardService.OnChange -= UpdateItems;
        }
    }
}