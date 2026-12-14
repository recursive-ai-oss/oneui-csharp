; Rules of the markup compiler. Ids are stable; see docs/diagnostics.md.

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|--------------------
OUI0001 | OneUI.Markup | Error | Template has no component class
OUI0002 | OneUI.Markup | Error | Template matches several classes
OUI0003 | OneUI.Markup | Error | Class cannot be a markup component
OUI0004 | OneUI.Markup | Error | Template syntax error
OUI0005 | OneUI.Markup | Error | State property cannot be generated
OUI0010 | OneUI.Markup | Error | Unknown element
OUI0011 | OneUI.Markup | Error | Unknown attribute
OUI0012 | OneUI.Markup | Error | Unknown directive
OUI0013 | OneUI.Markup | Error | Element not supported in a template
OUI0014 | OneUI.Markup | Error | Inline event attribute
OUI0015 | OneUI.Markup | Error | Dynamic style attribute
OUI0020 | OneUI.Markup | Error | Unknown event
OUI0021 | OneUI.Markup | Error | Handler not found
OUI0022 | OneUI.Markup | Error | Handler signature mismatch
OUI0030 | OneUI.Markup | Error | Invalid expression
OUI0031 | OneUI.Markup | Error | Unknown name in binding
OUI0032 | OneUI.Markup | Error | Binding type mismatch
OUI0040 | OneUI.Markup | Error | Cannot bind this
OUI0041 | OneUI.Markup | Error | Binding target not assignable
OUI0050 | OneUI.Markup | Error | else without if
OUI0051 | OneUI.Markup | Error | Invalid each
OUI0052 | OneUI.Markup | Error | Invalid control attribute
OUI0060 | OneUI.Markup | Error | Unknown component parameter
OUI0061 | OneUI.Markup | Error | Missing required parameter
OUI0062 | OneUI.Markup | Error | Parameter literal not supported
OUI0063 | OneUI.Markup | Error | Unknown slot
OUI0064 | OneUI.Markup | Error | Component name matches several referenced components
OUI0070 | OneUI.Markup | Error | Invalid ref
OUI0080 | OneUI.Markup | Error | Invalid custom element name
OUI0081 | OneUI.Markup | Error | Unknown property of a script element
OUI0082 | OneUI.Markup | Error | Unknown event of a script element
OUI0083 | OneUI.Markup | Error | Property value not supported
OUI0084 | OneUI.Markup | Warning | Unknown slot of a script element
OUI0085 | OneUI.Markup | Error | Templates take no '@' directives
OUI0086 | OneUI.Markup | Error | Invalid canvas size
OUI0087 | OneUI.Markup | Error | Invalid window or document element
OUI0088 | OneUI.Markup | Error | Invalid forward-attrs target
OUI0089 | OneUI.Markup | Error | Attribute cannot be forwarded
OUI0090 | OneUI.Markup | Error | Invalid iframe attribute value
OUI0100 | OneUI.Markup | Error | CSS syntax error
OUI0101 | OneUI.Markup | Error | Unsupported CSS property
OUI0102 | OneUI.Markup | Error | Invalid CSS value
OUI0103 | OneUI.Markup | Error | Unsupported CSS construct
OUI0104 | OneUI.Markup | Error | CSS property not allowed in a pseudo-element
OUI0110 | OneUI.Markup | Error | Generated code error
OUI0105 | OneUI.Markup | Error | Invalid @container query
OUI0106 | OneUI.Markup | Error | Invalid @property or @counter-style rule
