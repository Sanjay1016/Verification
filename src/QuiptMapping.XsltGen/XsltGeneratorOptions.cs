namespace QuiptMapping.XsltGen;

/// <summary>
/// Options for XSLT generation.
/// </summary>
public class XsltGeneratorOptions
{
    /// <summary>
    /// Name of the root wrapper element (default: ChannelListing).
    /// </summary>
    public string RootElementName { get; init; } = "ChannelListing";

    /// <summary>
    /// XPath to select each item to transform (default: matches Quipt InventoryVirtualResult).
    /// </summary>
    public string ItemSelectorXPath { get; init; } = "//*[local-name()='InventoryVirtualResult']";

    /// <summary>
    /// XPath pattern for sourcing attribute values. {0} = source attribute key (e.g., Code value).
    /// Default targets Quipt Catalog/Attributes/Attribute structure.
    /// </summary>
    public string AttributeValueXPathPattern { get; init; } =
        ".//*[local-name()='Catalog']/*[local-name()='Attributes']/*[local-name()='Attribute'][*[local-name()='Code']='{0}']/*[local-name()='Value']/*[local-name()='string']";

    /// <summary>
    /// Whether to create a wrapper for multiple items (default: true).
    /// When true, output is &lt;ChannelListings&gt;&lt;ChannelListing&gt;...&lt;/ChannelListing&gt;...&lt;/ChannelListings&gt;
    /// </summary>
    public bool WrapMultipleItems { get; init; } = true;

    /// <summary>
    /// Wrapper element for multiple items (default: ChannelListings).
    /// </summary>
    public string MultipleItemsWrapperName { get; init; } = "ChannelListings";
}
