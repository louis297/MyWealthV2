using System.Net;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.HtmlRendering.Infrastructure;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MyWealthV2.Application.FunctionalTests.BackOffice;

// BL0006: the render tree is the only way to the event handlers of a page without a browser.
#pragma warning disable BL0006

/// <summary>A page of the Back Office that runs in the test, with no browser and no circuit: a test fills its fields, clicks its
/// buttons and submits its forms, and reads the markup after each. A GET shows only the first render.</summary>
internal sealed class LivePage : StaticHtmlRenderer, IAsyncDisposable
{
    private readonly AsyncServiceScope _scope;
    private int _root;

    private LivePage(AsyncServiceScope scope)
        : base(scope.ServiceProvider, scope.ServiceProvider.GetRequiredService<ILoggerFactory>()) =>
        _scope = scope;

    public static async Task<LivePage> OpenAsync<TPage>(IServiceProvider host, IDictionary<string, object?> parameters)
        where TPage : IComponent
    {
        var scope = host.CreateAsyncScope();
        // A form element is written with the address of its page, which the host sets when a request or a circuit starts.
        ((IHostEnvironmentNavigationManager)scope.ServiceProvider.GetRequiredService<NavigationManager>())
            .Initialize("https://localhost/", "https://localhost/");
        var page = new LivePage(scope);
        await page.Dispatcher.InvokeAsync(async () =>
        {
            page._root = page.AssignRootComponentId(page.InstantiateComponent(typeof(TPage)));
            await page.RenderRootComponentAsync(page._root, ParameterView.FromDictionary(parameters));
        });
        return page;
    }

    /// <summary>The markup as it is now, with entities decoded.</summary>
    public Task<string> MarkupAsync() => Dispatcher.InvokeAsync(() =>
    {
        using var writer = new StringWriter();
        WriteComponentHtml(_root, writer);
        return WebUtility.HtmlDecode(writer.ToString());
    });

    /// <summary>Clicks the button with the label inside the element that has the attribute with the value.</summary>
    public Task ClickAsync(string attribute, string value, string label) => Dispatcher.InvokeAsync(() =>
    {
        var button = Elements()
            .Where(element => element.Name == "button" && element.Text.Trim() == label)
            .Where(element => element.SelfAndAncestors().Any(at => at.Attributes.GetValueOrDefault(attribute)?.ToString() == value))
            .ShouldHaveSingleItem($"a button {label} in {attribute} {value}");
        return DispatchEventAsync(button.Handlers["onclick"], null, new MouseEventArgs());
    });

    /// <summary>Types a value into the field with the label, in the form with the submit button.</summary>
    public Task FillAsync(string submitLabel, string fieldLabel, string value) => Dispatcher.InvokeAsync(() =>
    {
        var elements = Elements();
        var form = Form(elements, submitLabel);
        var label = elements.FirstOrDefault(element =>
                element.Name == "label" && element.Text.Trim() == fieldLabel && element.SelfAndAncestors().Contains(form))
            .ShouldNotBeNull($"a field {fieldLabel} in the form {submitLabel}");
        var input = elements.Where(element => element.Name == "input" && Equals(element.Attributes.GetValueOrDefault("id"), label.Attributes["for"]))
            .ShouldHaveSingleItem($"the input of {fieldLabel}");
        return DispatchEventAsync(input.Handlers["onchange"], null, new ChangeEventArgs { Value = value });
    });

    /// <summary>Submits the form with the submit button.</summary>
    public Task SubmitAsync(string submitLabel) => Dispatcher.InvokeAsync(() =>
        DispatchEventAsync(Form(Elements(), submitLabel).Handlers["onsubmit"], null, EventArgs.Empty));

    public new async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _scope.DisposeAsync();
    }

    private static Element Form(IReadOnlyList<Element> elements, string submitLabel) =>
        elements.Where(element =>
                element.Name == "button" && element.Text.Trim() == submitLabel && Equals(element.Attributes.GetValueOrDefault("type"), "submit"))
            .ShouldHaveSingleItem($"a form with the button {submitLabel}")
            .SelfAndAncestors().First(element => element.Name == "form");

    private List<Element> Elements()
    {
        var found = new List<Element>();
        Collect(_root, null, found);
        return found;
    }

    private void Collect(int componentId, Element? parent, List<Element> found)
    {
        var frames = GetCurrentRenderTreeFrames(componentId);
        Collect(frames.Array, 0, frames.Count, parent, found);
    }

    private void Collect(RenderTreeFrame[] frames, int start, int end, Element? parent, List<Element> found)
    {
        for (var index = start; index < end; index++)
        {
            var frame = frames[index];
            switch (frame.FrameType)
            {
                case RenderTreeFrameType.Element:
                    var element = new Element(frame.ElementName, parent);
                    found.Add(element);
                    Collect(frames, index + 1, index + frame.ElementSubtreeLength, element, found);
                    index += frame.ElementSubtreeLength - 1;
                    break;
                case RenderTreeFrameType.Attribute when parent is not null && frame.AttributeEventHandlerId != 0:
                    parent.Handlers[frame.AttributeName] = frame.AttributeEventHandlerId;
                    break;
                case RenderTreeFrameType.Attribute when parent is not null:
                    parent.Attributes[frame.AttributeName] = frame.AttributeValue;
                    break;
                case RenderTreeFrameType.Text or RenderTreeFrameType.Markup:
                    var text = frame.FrameType == RenderTreeFrameType.Text ? frame.TextContent : frame.MarkupContent;
                    foreach (var open in parent?.SelfAndAncestors() ?? [])
                    {
                        open.Text += text;
                    }

                    break;
                case RenderTreeFrameType.Component:
                    // The attributes of a component are its parameters; its elements are in its own frames.
                    Collect(frame.ComponentId, parent, found);
                    index += frame.ComponentSubtreeLength - 1;
                    break;
            }
        }
    }

    private sealed class Element(string name, Element? parent)
    {
        public string Name { get; } = name;

        public string Text { get; set; } = "";

        public Dictionary<string, object?> Attributes { get; } = [];

        public Dictionary<string, ulong> Handlers { get; } = [];

        public IEnumerable<Element> SelfAndAncestors()
        {
            for (var element = this; element is not null; element = element.Parent)
            {
                yield return element;
            }
        }

        private Element? Parent { get; } = parent;
    }
}
