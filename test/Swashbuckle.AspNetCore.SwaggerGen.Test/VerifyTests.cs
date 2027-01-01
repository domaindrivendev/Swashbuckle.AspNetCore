using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.XPath;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Constraints;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen.Test.Fixtures;
using Swashbuckle.AspNetCore.TestSupport;

namespace Swashbuckle.AspNetCore.SwaggerGen.Test;

public partial class VerifyTests
{
    private static string SnapshotsDirectory { get; } = $"snapshots/{Environment.Version.Major}_{Environment.Version.Minor}";

    [Fact]
    public async Task ApiDescriptionsWithMatchingGroupName()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithNoParameters), groupName: "v1", httpMethod: "POST", relativePath: "resource"),

                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithNoParameters), groupName: "v1", httpMethod: "GET", relativePath: "resource"),

                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithNoParameters), groupName: "v2", httpMethod: "POST", relativePath: "resource"),
            ],
            options: new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo>
                {
                    ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" }
                }
            }
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task ActionWithRouteNameMetadata()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithRouteNameMetadata), groupName: "v1", httpMethod: "POST", relativePath: "resource"),
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task ActionWithEndpointNameMetadata()
    {
        var methodInfo = typeof(FakeController).GetMethod(nameof(FakeController.ActionWithParameter));
        var actionDescriptor = new ActionDescriptor
        {
            EndpointMetadata = [new EndpointNameMetadata("SomeEndpointName")],
            RouteValues = new Dictionary<string, string>
            {
                ["controller"] = methodInfo.DeclaringType.Name.Replace("Controller", string.Empty)
            }
        };
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create(actionDescriptor, methodInfo, groupName: "v1", httpMethod: "POST", relativePath: "resource"),
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task ActionWithProvidedOpenApiMetadata()
    {
        var methodInfo = typeof(FakeController).GetMethod(nameof(FakeController.ActionWithParameter));
        var actionDescriptor = new ActionDescriptor
        {
            EndpointMetadata =
            [
                new OpenApiOperation
                {
                    OperationId = "OperationIdSetInMetadata",
                    Parameters =
                    [
                        new OpenApiParameter
                        {
                            Name = "ParameterInMetadata"
                        }
                    ]
                }
            ],
            RouteValues = new Dictionary<string, string>
            {
                ["controller"] = methodInfo.DeclaringType.Name.Replace("Controller", string.Empty)
            }
        };
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create(actionDescriptor, methodInfo, groupName: "v1", httpMethod: "POST", relativePath: "resource"),
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task ActionWithProducesAttributeAndProvidedOpenApiOperation()
    {
        var methodInfo = typeof(FakeController).GetMethod(nameof(FakeController.ActionWithProducesAttribute));
        var actionDescriptor = new ActionDescriptor
        {
            EndpointMetadata =
            [
                new OpenApiOperation
                {
                    OperationId = "OperationIdSetInMetadata",
                    Responses = new()
                    {
                        ["200"] = new OpenApiResponse()
                        {
                            Content = new Dictionary<string, IOpenApiMediaType>
                            {
                                ["application/someMediaType"] = new OpenApiMediaType()
                            }
                        }
                    }
                }
            ],
            RouteValues = new Dictionary<string, string>
            {
                ["controller"] = methodInfo.DeclaringType.Name.Replace("Controller", string.Empty)
            }
        };
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create(
                    actionDescriptor,
                    methodInfo,
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "resource",
                    supportedResponseTypes:
                    [
                        new ApiResponseType()
                        {
                            StatusCode = 200,
                            Type = typeof(TestDto)
                        }
                    ]),
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task ActionWithConsumesAttributeAndProvidedOpenApiOperation()
    {
        var methodInfo = typeof(FakeController).GetMethod(nameof(FakeController.ActionWithConsumesAttribute));
        var actionDescriptor = new ActionDescriptor
        {
            EndpointMetadata =
            [
                new OpenApiOperation
                {
                    OperationId = "OperationIdSetInMetadata",
                    RequestBody = new OpenApiRequestBody()
                    {
                        Content = new Dictionary<string, IOpenApiMediaType>
                        {
                            ["application/someMediaType"] = new OpenApiMediaType()
                        }
                    }
                }
            ],
            RouteValues = new Dictionary<string, string>
            {
                ["controller"] = methodInfo.DeclaringType.Name.Replace("Controller", string.Empty)
            }
        };
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create(
                    actionDescriptor,
                    methodInfo,
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "resource",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription()
                        {
                            Name = "param",
                            Source = BindingSource.Body,
                            ModelMetadata = ModelMetadataFactory.CreateForType(typeof(TestDto))
                        }
                    ]),
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task ActionWithParameterAndProvidedOpenApiOperation()
    {
        var methodInfo = typeof(FakeController).GetMethod(nameof(FakeController.ActionWithParameter));
        var actionDescriptor = new ActionDescriptor
        {
            EndpointMetadata =
            [
                new OpenApiOperation
                {
                    OperationId = "OperationIdSetInMetadata",
                    Parameters =
                    [
                        new OpenApiParameter
                        {
                            Name = "ParameterInMetadata"
                        }
                    ]
                }
            ],
            RouteValues = new Dictionary<string, string>
            {
                ["controller"] = methodInfo.DeclaringType.Name.Replace("Controller", string.Empty)
            }
        };
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create(
                    actionDescriptor,
                    methodInfo,
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "resource",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "ParameterInMetadata",
                            ModelMetadata = ModelMetadataFactory.CreateForType(typeof(string)),
                            Type = typeof(string)
                        }
                    ]),
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task ActionHasObsoleteAttribute()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithObsoleteAttribute), groupName: "v1", httpMethod: "POST", relativePath: "resource"),
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task SortKeySelectorIsSpecified()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithNoParameters), groupName: "v1", httpMethod: "POST", relativePath: "resource3"),

                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithNoParameters), groupName: "v1", httpMethod: "POST", relativePath: "resource1"),

                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithNoParameters), groupName: "v1", httpMethod: "POST", relativePath: "resource2"),
            ],
            options: new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo>
                {
                    ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" }
                },
                SortKeySelector = (apiDesc) => apiDesc.RelativePath
            }
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task TagSelectorIsSpecified()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithNoParameters), groupName: "v1", httpMethod: "POST", relativePath: "resource"),
            ],
            options: new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo>
                {
                    ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" }
                },
                TagsSelector = (apiDesc) => [apiDesc.RelativePath]
            }
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task EndpointMetadataHasTags()
    {
        var methodInfo = typeof(FakeController).GetMethod(nameof(FakeController.ActionWithParameter));
        var actionDescriptor = new ActionDescriptor
        {
            EndpointMetadata = [new TagsAttribute("Some", "Tags", "Here")],
            RouteValues = new Dictionary<string, string>
            {
                ["controller"] = methodInfo.DeclaringType.Name.Replace("Controller", string.Empty)
            }
        };
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create(actionDescriptor, methodInfo, groupName: "v1", httpMethod: "POST", relativePath: "resource"),
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Theory]
    [InlineData(nameof(BindingSource.Query))]
    [InlineData(nameof(BindingSource.Header))]
    [InlineData(nameof(BindingSource.Path))]
    [InlineData(null)]
    public async Task ApiParametersThatAreNotBoundToBodyOrForm(string bindingSourceId)
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithParameter),
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "resource",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "param",
                            Source = (bindingSourceId != null) ? new BindingSource(bindingSourceId, null, false, true) : null
                        }
                    ])
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verifier.Verify(ToJson(document))
            .UseDirectory(SnapshotsDirectory)
            .UseParameters(bindingSourceId);
    }

    [Fact]
    public async Task OperationHasSwaggerIgnoreAttribute()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithSwaggerIgnoreAttribute),
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "ignored",
                    parameterDescriptions: []
                )
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task ActionParameterHasBindNeverAttribute()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithParameterWithBindNeverAttribute),
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "resource",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "param",
                            Source = BindingSource.Query
                        }
                    ])
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task ActionParameterHasSwaggerIgnoreAttribute()
    {
        var subject = Subject(
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithIntParameterWithSwaggerIgnoreAttribute),
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "resource",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "param",
                            Source = BindingSource.Query
                        }
                    ]
                )
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Theory]
    [InlineData(nameof(FakeController.ActionWithAcceptFromHeaderParameter))]
    [InlineData(nameof(FakeController.ActionWithContentTypeFromHeaderParameter))]
    [InlineData(nameof(FakeController.ActionWithAuthorizationFromHeaderParameter))]
    public async Task ActionsWithIllegalHeaderParameters(string action)
    {
        var illegalParameter = typeof(FakeController).GetMethod(action).GetParameters()[0];
        var fromHeaderAttribute = illegalParameter.GetCustomAttribute<FromHeaderAttribute>();

        var subject = Subject(
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => action,
                    groupName: "v1",
                    httpMethod: "GET",
                    relativePath: "resource",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = fromHeaderAttribute?.Name ?? illegalParameter.Name,
                            Source = BindingSource.Header,
                            ModelMetadata = ModelMetadataFactory.CreateForParameter(illegalParameter)
                        },
                        new ApiParameterDescription
                        {
                            Name = "param",
                            Source = BindingSource.Header
                        }
                    ]
                )
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verifier.Verify(ToJson(document))
            .UseDirectory(SnapshotsDirectory)
            .UseParameters(action);
    }

    [Theory]
    [InlineData(nameof(FakeController.ActionWithAcceptFromHeaderParameter))]
    [InlineData(nameof(FakeController.ActionWithContentTypeFromHeaderParameter))]
    [InlineData(nameof(FakeController.ActionWithAuthorizationFromHeaderParameter))]
    public async Task ActionParameterIsIllegalHeaderParameterWithProvidedOpenApiOperation(string action)
    {
        var illegalParameter = typeof(FakeController).GetMethod(action).GetParameters()[0];
        var fromHeaderAttribute = illegalParameter.GetCustomAttribute<FromHeaderAttribute>();
        var illegalParameterName = fromHeaderAttribute?.Name ?? illegalParameter.Name;
        var methodInfo = typeof(FakeController).GetMethod(action);
        var actionDescriptor = new ActionDescriptor
        {
            EndpointMetadata =
            [
                new OpenApiOperation
                {
                    OperationId = "OperationIdSetInMetadata",
                    Parameters =
                    [
                        new OpenApiParameter
                        {
                            Name = illegalParameterName,
                        },
                        new OpenApiParameter
                        {
                            Name = "param",
                        }
                    ]
                }
            ],
            RouteValues = new Dictionary<string, string>
            {
                ["controller"] = methodInfo.DeclaringType.Name.Replace("Controller", string.Empty)
            }
        };
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create(
                    actionDescriptor,
                    methodInfo,
                    groupName: "v1",
                    httpMethod: "GET",
                    relativePath: "resource",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = illegalParameterName,
                            Source = BindingSource.Header,
                            ModelMetadata = ModelMetadataFactory.CreateForParameter(illegalParameter)
                        },
                        new ApiParameterDescription
                        {
                            Name = "param",
                            Source = BindingSource.Header,
                            ModelMetadata = ModelMetadataFactory.CreateForType(typeof(string)),
                            Type = typeof(string)
                        }
                    ]),
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verifier.Verify(ToJson(document))
            .UseDirectory(SnapshotsDirectory)
            .UseParameters(action)
            .UseMethodName("IllegalHeaderForOperation");
    }

    [Fact]
    public async Task ApiParameterIsBoundToPath()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithParameter),
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "resource",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "param",
                            Source = BindingSource.Path
                        }
                    ])
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task ActionWithCustomDataTypeQueryParameter()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create(
                    methodInfo: typeof(FakeController).GetMethod(nameof(FakeController.ActionWithParameterWithCustomDataTypeAttribute)),
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "resource",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "param",
                            Source = BindingSource.Query
                        }
                    ])
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Theory]
    [InlineData(nameof(FakeController.ActionWithFromQueryHiddenPropertyModel), typeof(FakeController.QueryModelWithHiddenPropertyOfDifferentType))]
    [InlineData(nameof(FakeController.ActionWithFromQuerySameTypeHiddenPropertyModel), typeof(FakeController.QueryModelWithHiddenPropertyOfSameType))]
    public async Task ActionWithFromQueryHiddenPropertyModel(string action, Type modelType)
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create(
                    methodInfo: typeof(FakeController).GetMethod(action),
                    groupName: "v1",
                    httpMethod: "GET",
                    relativePath: "resource",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "code",
                            Source = BindingSource.Query,
                            ModelMetadata = ModelMetadataFactory.CreateForProperty(
                                modelType,
                                nameof(FakeController.BaseQueryModel.Code))
                        }
                    ])
            ]
        );

        var document = subject.GetSwagger("v1");
        await Verifier.Verify(ToJson(document))
            .UseDirectory(SnapshotsDirectory)
            .UseParameters(action);
    }

    [Fact]
    public async Task ActionWithFromQueryInheritedInterfaceModel()
    {
        using var xml = File.OpenText(typeof(FakeController).Assembly.GetName().Name + ".xml");
        var members = XmlCommentsDocumentHelper.CreateMemberDictionary(new XPathDocument(xml));

        var apiDescription = ApiDescriptionFactory.Create(
            methodInfo: typeof(FakeController).GetMethod(nameof(FakeController.ActionWithInheritedInterfaceQueryModel)),
            groupName: "v1",
            httpMethod: "GET",
            relativePath: "resource",
            parameterDescriptions:
            [
                new ApiParameterDescription
                {
                    Name = nameof(FakeController.IChildQueryModel.Value),
                    Source = BindingSource.Query,
                    ModelMetadata = ModelMetadataFactory.CreateForProperty(
                        typeof(FakeController.IChildQueryModel),
                        nameof(FakeController.IChildQueryModel.Value))
                },
                new ApiParameterDescription
                {
                    Name = nameof(FakeController.IParentQueryModel.ParentValue),
                    Source = BindingSource.Query,
                    ModelMetadata = ModelMetadataFactory.CreateForProperty(
                        typeof(FakeController.IChildQueryModel),
                        nameof(FakeController.IParentQueryModel.ParentValue))
                }
            ]);

        foreach (var parameter in apiDescription.ParameterDescriptions)
        {
            parameter.ParameterDescriptor = apiDescription.ActionDescriptor.Parameters.Single();
        }

        var subject = Subject(
            apiDescriptions: [apiDescription],
            options: new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo>
                {
                    ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" }
                },
                ParameterFilters = [new XmlCommentsParameterFilter(members, new())]
            }
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Theory]
    [InlineData(nameof(FakeController.ActionWithParameterWithRequiredAttribute))]
    [InlineData(nameof(FakeController.ActionWithParameterWithBindRequiredAttribute))]
    public async Task ActionWithRequiredQueryParameter(string action)
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create(
                    methodInfo: typeof(FakeController).GetMethod(action),
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "resource",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "param",
                            Source = BindingSource.Query
                        }
                    ])
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verifier.Verify(ToJson(document))
            .UseDirectory(SnapshotsDirectory)
            .UseParameters(action);
    }

    [Theory]
    [InlineData(nameof(FakeController.ActionWithParameterWithRequiredAttribute))]
    [InlineData(nameof(FakeController.ActionWithParameterWithBindRequiredAttribute))]
    public async Task ActionWithRequiredBodyParameter(string action)
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create(
                    methodInfo: typeof(FakeController).GetMethod(action),
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "resource",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "param",
                            Source = BindingSource.Body,
                        }
                    ],
                    supportedRequestFormats:
                    [
                        new ApiRequestFormat { MediaType = "application/json" }
                    ])
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verifier.Verify(ToJson(document))
            .UseDirectory(SnapshotsDirectory)
            .UseParameters(action);
    }

    [Fact]
    public async Task ActionWithRequiredMember()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create(
                    methodInfo: typeof(FakeController).GetMethod(nameof(FakeController.ActionWithRequiredMember)),
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "resource",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "param",
                            Source = BindingSource.Query,
                            ModelMetadata = ModelMetadataFactory.CreateForProperty(typeof(FakeController.TypeWithRequiredProperty), "RequiredProperty")
                        }
                    ])
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task EndpointMetadataHasSummaryAttribute()
    {
        var methodInfo = typeof(FakeController).GetMethod(nameof(FakeController.ActionWithParameter));
        var actionDescriptor = new ActionDescriptor
        {
            EndpointMetadata = [new EndpointSummaryAttribute("A Test Summary")],
            RouteValues = new Dictionary<string, string>
            {
                ["controller"] = methodInfo.DeclaringType.Name.Replace("Controller", string.Empty)
            }
        };
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create(actionDescriptor, methodInfo, groupName: "v1", httpMethod: "POST", relativePath: "resource"),
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task EndpointMetadataHasDescriptionAttribute()
    {
        var methodInfo = typeof(FakeController).GetMethod(nameof(FakeController.ActionWithParameter));
        var actionDescriptor = new ActionDescriptor
        {
            EndpointMetadata = [new EndpointDescriptionAttribute("A Test Description")],
            RouteValues = new Dictionary<string, string>
            {
                ["controller"] = methodInfo.DeclaringType.Name.Replace("Controller", string.Empty)
            }
        };
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create(actionDescriptor, methodInfo, groupName: "v1", httpMethod: "POST", relativePath: "resource"),
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task ApiParameterDescriptionForBodyIsRequired()
    {
        static void Execute(object obj) { }

        Action<object> action = Execute;

        var actionDescriptor = new ActionDescriptor
        {
            RouteValues = new Dictionary<string, string>
            {
                ["controller"] = "Foo",
            }
        };

        var parameter = new ApiParameterDescription
        {
            Name = "obj",
            Source = BindingSource.Body,
            IsRequired = true,
            Type = typeof(object),
            ModelMetadata = ModelMetadataFactory.CreateForParameter(action.Method.GetParameters()[0])
        };

        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create(actionDescriptor, action.Method, groupName: "v1", httpMethod: "POST", relativePath: "resource", parameterDescriptions: [parameter]),
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task ApiParameterHasNoCorrespondingActionParameter()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithNoParameters),
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "resource",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "param",
                            Source = BindingSource.Path
                        }
                    ])
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task ApiParametersWithRouteConstraintsHaveNoCorrespondingActionParameters()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithNoParameters),
                    groupName: "v1",
                    httpMethod: "GET",
                    relativePath: "resource/{bool}/{custom}/{datetime}/{decimal}/{double}/{float}/{guid}/{int}/{long}/{maxLength}/{min}/{none}",
                    parameterDescriptions:
                    [
                        CreatePathParameter("bool", new BoolRouteConstraint()),
                        CreatePathParameter("custom", new CustomRouteConstraint()),
                        CreatePathParameter("datetime", new DateTimeRouteConstraint()),
                        CreatePathParameter("decimal", new DecimalRouteConstraint()),
                        CreatePathParameter("double", new DoubleRouteConstraint()),
                        CreatePathParameter("float", new FloatRouteConstraint()),
                        CreatePathParameter("guid", new GuidRouteConstraint()),
                        CreatePathParameter("int", new IntRouteConstraint(), new RangeRouteConstraint(1, 10)),
                        CreatePathParameter("long", new LongRouteConstraint()),
                        CreatePathParameter("maxLength", new MaxLengthRouteConstraint(3)),
                        CreatePathParameter("min", new MinRouteConstraint(1)),
                        CreatePathParameter("none"),
                    ])
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);

        static ApiParameterDescription CreatePathParameter(string name, params IRouteConstraint[] constraints) => new()
        {
            Name = name,
            Source = BindingSource.Path,
            RouteInfo = new ApiParameterRouteInfo { Constraints = constraints }
        };
    }

    [Fact]
    public async Task ApiParametersThatAreBoundToForm()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithMultipleParameters),
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "resource",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "param1",
                            Source = BindingSource.Form,
                        },
                        new ApiParameterDescription
                        {
                            Name = "param2",
                            Source = BindingSource.Form,
                        }

                    ]
                )
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Theory]
    [InlineData("Body")]
    [InlineData("Form")]
    public async Task ActionHasConsumesAttribute(string bindingSourceId)
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithConsumesAttribute),
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "resource",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "param",
                            Source = new BindingSource(bindingSourceId, null, false, true)
                        }
                    ])
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verifier.Verify(ToJson(document))
            .UseDirectory(SnapshotsDirectory)
            .UseParameters(bindingSourceId);
    }

    [Theory]
    [InlineData("Body")]
    [InlineData("Form")]
    public async Task ActionConsumesAttributeOverridesControllerConsumesAttribute(string bindingSourceId)
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeControllerWithConsumesAttribute>(
                    c => nameof(c.ActionWithConsumesAttribute),
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "resource",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "param",
                            Source = new BindingSource(bindingSourceId, null, false, true)
                        }
                    ])
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verifier.Verify(ToJson(document))
            .UseDirectory(SnapshotsDirectory)
            .UseParameters(bindingSourceId);
    }

    [Theory]
    [InlineData("Body")]
    [InlineData("Form")]
    public async Task ActionUsesControllerConsumesAttributeWhenActionHasNone(string bindingSourceId)
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeControllerWithConsumesAttribute>(
                    c => nameof(c.ActionWithoutConsumesAttribute),
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "resource",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "param",
                            Source = new BindingSource(bindingSourceId, null, false, true)
                        }
                    ])
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verifier.Verify(ToJson(document))
            .UseDirectory(SnapshotsDirectory)
            .UseParameters(bindingSourceId);
    }

    [Fact]
    public async Task ActionWithReturnValueAndSupportedResponseTypes()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithReturnValue),
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "resource",
                    supportedResponseTypes:
                    [
                        new ApiResponseType
                        {
                            ApiResponseFormats = [new ApiResponseFormat { MediaType = "application/json" }],
                            StatusCode = 200,
                        },
                        new ApiResponseType
                        {
                            ApiResponseFormats = [new ApiResponseFormat { MediaType = "application/json" }],
                            StatusCode = 400
                        },
                        new ApiResponseType
                        {
                            ApiResponseFormats = [new ApiResponseFormat { MediaType = "application/json" }],
                            StatusCode = 422
                        },
                        new ApiResponseType
                        {
                            ApiResponseFormats = [new ApiResponseFormat { MediaType = "application/json" }],
                            IsDefaultResponse = true
                        }

                    ]
                )
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task ActionHasFileResult()
    {
        var apiDescription = ApiDescriptionFactory.Create<FakeController>(
            c => nameof(c.ActionWithFileResult),
            groupName: "v1",
            httpMethod: "POST",
            relativePath: "resource",
            supportedResponseTypes:
            [
                new ApiResponseType
                {
                    ApiResponseFormats = [new ApiResponseFormat { MediaType = "application/zip" }],
                    StatusCode = 200,
                    Type = typeof(FileContentResult)
                }
            ]);

        // ASP.NET Core sets ModelMetadata to null for FileResults
        apiDescription.SupportedResponseTypes[0].ModelMetadata = null;

        var subject = Subject(
            apiDescriptions: [apiDescription]
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task ActionHasProducesAttribute()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithProducesAttribute),
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "resource",
                    supportedResponseTypes:
                    [
                        new ApiResponseType
                        {
                            ApiResponseFormats = [new ApiResponseFormat { MediaType = "application/json" }],
                            StatusCode = 200,
                        }
                    ])
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task ConflictingActionsResolverIsSpecified()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithNoParameters), groupName: "v1", httpMethod: "POST", relativePath: "resource"),

                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithNoParameters), groupName: "v1", httpMethod: "POST", relativePath: "resource")
            ],
            options: new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo>
                {
                    ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" }
                },
                ConflictingActionsResolver = (apiDescriptions) => apiDescriptions.First()
            }
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task ActionHavingFromFormAttributeButNotWithIFormFile()
    {
        var parameterInfo = typeof(FakeController)
            .GetMethod(nameof(FakeController.ActionHavingFromFormAttributeButNotWithIFormFile))
            .GetParameters()[0];

        var fileUploadParameterInfo = typeof(FakeController)
            .GetMethod(nameof(FakeController.ActionHavingFromFormAttributeButNotWithIFormFile))
            .GetParameters()[1];

        var subject = Subject(
            apiDescriptions:
            [
               ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionHavingFromFormAttributeButNotWithIFormFile),
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "resource",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "param1", // Name of the parameter
                            Type = typeof(string), // Type of the parameter
                            ParameterDescriptor = new ControllerParameterDescriptor { ParameterInfo = parameterInfo }
                        },
                        new ApiParameterDescription
                        {
                            Name = "param2", // Name of the parameter
                            Type = typeof(IFormFile), // Type of the parameter
                            ParameterDescriptor = new ControllerParameterDescriptor { ParameterInfo = fileUploadParameterInfo }
                        }
                    ])
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task ActionHavingFromFormAttributeWithSwaggerIgnore()
    {
        var propertyIgnored = typeof(SwaggerIngoreAnnotatedType).GetProperty(nameof(SwaggerIngoreAnnotatedType.IgnoredString));
        var modelMetadataIgnored = new DefaultModelMetadata(
                                new DefaultModelMetadataProvider(new FakeICompositeMetadataDetailsProvider()),
                                new FakeICompositeMetadataDetailsProvider(),
                                new DefaultMetadataDetails(ModelMetadataIdentity.ForProperty(propertyIgnored, typeof(string), typeof(SwaggerIngoreAnnotatedType)), ModelAttributes.GetAttributesForProperty(typeof(SwaggerIngoreAnnotatedType), propertyIgnored)));

        var propertyNotIgnored = typeof(SwaggerIngoreAnnotatedType).GetProperty(nameof(SwaggerIngoreAnnotatedType.NotIgnoredString));
        var modelMetadataNotIgnored = new DefaultModelMetadata(
                                new DefaultModelMetadataProvider(new FakeICompositeMetadataDetailsProvider()),
                                new FakeICompositeMetadataDetailsProvider(),
                                new DefaultMetadataDetails(ModelMetadataIdentity.ForProperty(propertyNotIgnored, typeof(string), typeof(SwaggerIngoreAnnotatedType)), ModelAttributes.GetAttributesForProperty(typeof(SwaggerIngoreAnnotatedType), propertyNotIgnored)));
        var subject = Subject(
            apiDescriptions:
            [
               ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionHavingFromFormAttributeWithSwaggerIgnore),
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "resource",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = nameof(SwaggerIngoreAnnotatedType.IgnoredString),
                            Source = BindingSource.Form,
                            Type = typeof(string),
                            ModelMetadata = modelMetadataIgnored
                        },
                        new ApiParameterDescription
                        {
                            Name = nameof(SwaggerIngoreAnnotatedType.NotIgnoredString),
                            Source = BindingSource.Form,
                            Type = typeof(string),
                            ModelMetadata = modelMetadataNotIgnored
                        }
                    ])
            ]
        );
        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task ActionHavingNamedFromFormParameters()
    {
        var parameters = typeof(FakeController)
            .GetMethod(nameof(FakeController.ActionHavingNamedFromFormParameters))
            .GetParameters();

        var descriptors = parameters
            .Select((parameter) => new ControllerParameterDescriptor
            {
                Name = parameter.Name,
                ParameterType = parameter.ParameterType,
                ParameterInfo = parameter,
                BindingInfo = BindingInfo.GetBindingInfo(parameter.GetCustomAttributes()),
            })
            .ToArray();

        var apiDescription = ApiDescriptionFactory.Create<FakeController>(
            c => nameof(c.ActionHavingNamedFromFormParameters),
            groupName: "v1",
            httpMethod: "POST",
            relativePath: "resource");

        apiDescription.ParameterDescriptions.Add(new ApiParameterDescription
        {
            Name = "Id",
            Source = BindingSource.Form,
            Type = typeof(int),
            ModelMetadata = ModelMetadataFactory.CreateForParameter(parameters[0]),
            ParameterDescriptor = descriptors[0],
        });

        foreach (var propertyName in new[] { nameof(FakeController.FormItem.Id), nameof(FakeController.FormItem.Name) })
        {
            var modelMetadata = ModelMetadataFactory.CreateForProperty(typeof(FakeController.FormItem), propertyName);
            var name = propertyName;

#if NET12_0_OR_GREATER
            // From ASP.NET Core 12, ApiExplorer adds the parameter's name itself (dotnet/aspnetcore#68344)
            name = $"{descriptors[1].BindingInfo.BinderModelName}.{name}";
#endif

            apiDescription.ParameterDescriptions.Add(new ApiParameterDescription
            {
                Name = name,
                Source = BindingSource.Form,
                Type = modelMetadata.ModelType,
                ModelMetadata = modelMetadata,
                ParameterDescriptor = descriptors[1],
            });
        }

        var subject = Subject(apiDescriptions: [apiDescription]);

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Theory]
    [InlineData(typeof(TypeWithValidationAttributes))]
    [InlineData(typeof(TypeWithValidationAttributesViaMetadataType))]
    public async Task GenerateSchema_BoundedDictionaries_UsesMinAndMaxProperties(Type type)
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithNoParameters),
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "resource",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "body",
                            Source = BindingSource.Body,
                            ModelMetadata = ModelMetadataFactory.CreateForType(type),
                            Type = type
                        }
                    ],
                    supportedRequestFormats: [new ApiRequestFormat { MediaType = "application/json" }])
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verifier.Verify(ToJson(document))
            .UseDirectory(SnapshotsDirectory)
            .UseTextForParameters(type.Name);
    }

    [Fact]
    public async Task GenerateSchema_PreservesIntermediateBaseProperties_WhenUsingOneOfPolymorphism()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeControllerWithInheritance>(
                    c => nameof(c.ActionWithDerivedObjectParameter),
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "resource",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "param1",
                            Source = BindingSource.Body,
                            Type = typeof(FakeControllerWithInheritance.MostDerivedClass),
                            ModelMetadata = ModelMetadataFactory.CreateForType(typeof(FakeControllerWithInheritance.MostDerivedClass)),
                        },
                    ],
                    supportedRequestFormats: [new ApiRequestFormat { MediaType = "application/json" }]),
                ApiDescriptionFactory.Create<FakeControllerWithInheritance>(
                    c => nameof(c.ActionWithDerivedObjectResponse),
                    groupName: "v1",
                    httpMethod: "GET",
                    relativePath: "resource",
                    parameterDescriptions: [],
                    supportedResponseTypes:
                    [
                        new ApiResponseType
                        {
                            ApiResponseFormats = [new ApiResponseFormat { MediaType = "application/json" }],
                            StatusCode = 200,
                            Type = typeof(FakeControllerWithInheritance.BaseClass),
                        },
                    ]),
                ApiDescriptionFactory.Create<FakeControllerWithInheritance>(
                    c => nameof(c.ActionWithDerivedObjectResponse_ExcludedFromInheritanceConfig),
                    groupName: "v1",
                    httpMethod: "GET",
                    relativePath: "resourceB",
                    parameterDescriptions: [],
                    supportedResponseTypes:
                    [
                        new ApiResponseType
                        {
                            ApiResponseFormats = [new ApiResponseFormat { MediaType = "application/json" }],
                            StatusCode = 200,
                            Type = typeof(FakeControllerWithInheritance.DerivedClass),
                        },
                    ]),
            ],
            configureSchemaGeneratorOptions: c =>
            {
                c.UseOneOfForPolymorphism = true;
                c.SubTypesSelector =
                    (type) =>
                        type == typeof(FakeControllerWithInheritance.BaseClass)
                            ? [typeof(FakeControllerWithInheritance.MostDerivedClass)]
                            : [];
            }
        );
        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task GenerateSchema_PreservesMultiLevelInheritance()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeControllerWithInheritance>(
                    c => nameof(c.ActionWithDerivedObjectParameter),
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "resource",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "param1",
                            Source = BindingSource.Body,
                            Type = typeof(FakeControllerWithInheritance.MostDerivedClass),
                            ModelMetadata = ModelMetadataFactory.CreateForType(typeof(FakeControllerWithInheritance.MostDerivedClass)),
                        },
                    ],
                    supportedRequestFormats: [new ApiRequestFormat { MediaType = "application/json" }]),
                ApiDescriptionFactory.Create<FakeControllerWithInheritance>(
                    c => nameof(c.ActionWithDerivedObjectResponse),
                    groupName: "v1",
                    httpMethod: "GET",
                    relativePath: "resource",
                    parameterDescriptions: [],
                    supportedResponseTypes:
                    [
                        new ApiResponseType
                        {
                            ApiResponseFormats = [new ApiResponseFormat { MediaType = "application/json" }],
                            StatusCode = 200,
                            Type = typeof(FakeControllerWithInheritance.BaseClass),
                        },
                    ]),
                ApiDescriptionFactory.Create<FakeControllerWithInheritance>(
                    c => nameof(c.ActionWithDerivedObjectResponse_ExcludedFromInheritanceConfig),
                    groupName: "v1",
                    httpMethod: "GET",
                    relativePath: "resourceB",
                    parameterDescriptions: [],
                    supportedResponseTypes:
                    [
                        new ApiResponseType
                        {
                            ApiResponseFormats = [new ApiResponseFormat { MediaType = "application/json" }],
                            StatusCode = 200,
                            Type = typeof(FakeControllerWithInheritance.DerivedClass),
                        },
                    ]),
            ],
            configureSchemaGeneratorOptions: c =>
            {
                c.UseOneOfForPolymorphism = true;
                c.SubTypesSelector =
                    (type) =>
                        type == typeof(FakeControllerWithInheritance.BaseClass) ? [typeof(FakeControllerWithInheritance.DerivedClass), typeof(FakeControllerWithInheritance.MostDerivedClass)]
                        : type == typeof(FakeControllerWithInheritance.DerivedClass) ? [typeof(FakeControllerWithInheritance.MostDerivedClass)]
                        : [];
            }
        );
        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task GetSwagger_Works_As_Expected_When_FromFormObject()
    {
        var subject = Subject(
            apiDescriptions:
            [
               ApiDescriptionFactory.Create<FakeController>(
                        c => nameof(c.ActionHavingFromFormAttributeWithSwaggerIgnore),
                        groupName: "v1",
                        httpMethod: "POST",
                        relativePath: "resource",
                        parameterDescriptions:
                        [
                            new ApiParameterDescription
                            {
                                Name = "param1",
                                Source = BindingSource.Form,
                                Type = typeof(SwaggerIngoreAnnotatedType),
                                ModelMetadata = ModelMetadataFactory.CreateForType(typeof(SwaggerIngoreAnnotatedType))
                            }
                        ])
            ]
        );
        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task GetSwagger_Works_As_Expected_When_FromFormObject_AndString()
    {
        var subject = Subject(
            apiDescriptions:
            [
               ApiDescriptionFactory.Create<FakeController>(
                        c => nameof(c.ActionHavingFromFormObjectAndString),
                        groupName: "v1",
                        httpMethod: "POST",
                        relativePath: "resource",
                        parameterDescriptions:
                        [
                            new ApiParameterDescription
                            {
                                Name = "param1",
                                Source = BindingSource.Form,
                                Type = typeof(SwaggerIngoreAnnotatedType),
                                ModelMetadata = ModelMetadataFactory.CreateForType(typeof(SwaggerIngoreAnnotatedType))
                            },
                            new ApiParameterDescription
                            {
                                Name = "param2",
                                Source = BindingSource.Form,
                                Type = typeof(string),
                                ModelMetadata = ModelMetadataFactory.CreateForType(typeof(string))
                            }
                        ])
            ]
        );
        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task GetSwagger_Works_As_Expected_When_TypeIsEnum_AndModelMetadataTypeIsString()
    {
        var subject = Subject(
            apiDescriptions:
            [
               ApiDescriptionFactory.Create<FakeController>(
                        c => nameof(c.ActionHavingEnum),
                        groupName: "v1",
                        httpMethod: "POST",
                        relativePath: "resource",
                        parameterDescriptions:
                        [
                            new ApiParameterDescription
                            {
                                Name = "param1",
                                Source = BindingSource.Query,
                                Type = typeof(IntEnum),
                                ModelMetadata = ModelMetadataFactory.CreateForType(typeof(string))
                            }
                        ])
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task GetSwagger_Copies_Description_From_GeneratedSchema()
    {
        var propertyEnum = typeof(TypeWithDefaultAttributeOnEnum).GetProperty(nameof(TypeWithDefaultAttributeOnEnum.EnumWithDefault));
        var modelMetadataForEnum = new DefaultModelMetadata(
                                new DefaultModelMetadataProvider(new FakeICompositeMetadataDetailsProvider()),
                                new FakeICompositeMetadataDetailsProvider(),
                                new DefaultMetadataDetails(ModelMetadataIdentity.ForProperty(propertyEnum, typeof(IntEnum), typeof(TypeWithDefaultAttributeOnEnum)), ModelAttributes.GetAttributesForProperty(typeof(TypeWithDefaultAttributeOnEnum), propertyEnum)));

        var propertyEnumArray = typeof(TypeWithDefaultAttributeOnEnum).GetProperty(nameof(TypeWithDefaultAttributeOnEnum.EnumArrayWithDefault));
        var modelMetadataForEnumArray = new DefaultModelMetadata(
                                new DefaultModelMetadataProvider(new FakeICompositeMetadataDetailsProvider()),
                                new FakeICompositeMetadataDetailsProvider(),
                                new DefaultMetadataDetails(ModelMetadataIdentity.ForProperty(propertyEnumArray, typeof(IntEnum[]), typeof(TypeWithDefaultAttributeOnEnum)), ModelAttributes.GetAttributesForProperty(typeof(TypeWithDefaultAttributeOnEnum), propertyEnumArray)));
        var subject = Subject(
           apiDescriptions:
           [
               ApiDescriptionFactory.Create<FakeController>(
                        c => nameof(c.ActionHavingFromFormAttributeWithSwaggerIgnore),
                        groupName: "v1",
                        httpMethod: "POST",
                        relativePath: "resource",
                        parameterDescriptions:
                        [
                            new ApiParameterDescription
                            {
                                Name = nameof(TypeWithDefaultAttributeOnEnum.EnumWithDefault),
                                Source = BindingSource.Query,
                                Type = typeof(IntEnum),
                                ModelMetadata = modelMetadataForEnum
                            },
                            new ApiParameterDescription
                            {
                                Name = nameof(TypeWithDefaultAttributeOnEnum.EnumArrayWithDefault),
                                Source = BindingSource.Query,
                                Type = typeof(IntEnum[]),
                                ModelMetadata = modelMetadataForEnumArray
                            }
                        ])
           ],
           schemaFilters: [new TestEnumSchemaFilter()]
       );
        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task GetSwagger_GenerateConsumesSchemas_ForProvidedOpenApiOperationWithSeveralFromForms()
    {
        var methodInfo = typeof(FakeController).GetMethod(nameof(FakeController.ActionWithConsumesAttribute));
        var actionDescriptor = new ActionDescriptor
        {
            EndpointMetadata =
                [
                    new OpenApiOperation
                    {
                        OperationId = "OperationIdSetInMetadata",
                        RequestBody = new OpenApiRequestBody()
                        {
                            Content = new Dictionary<string, IOpenApiMediaType>
                            {
                                ["application/someMediaType"] = new OpenApiMediaType()
                            }
                        }
                    }
                ],
            RouteValues = new Dictionary<string, string>
            {
                ["controller"] = methodInfo.DeclaringType.Name.Replace("Controller", string.Empty)
            }
        };
        var subject = Subject(
            apiDescriptions:
            [
                    ApiDescriptionFactory.Create(
                        actionDescriptor,
                        methodInfo,
                        groupName: "v1",
                        httpMethod: "POST",
                        relativePath: "resource",
                        parameterDescriptions:
                        [
                            new ApiParameterDescription()
                            {
                                Name = "param",
                                Source = BindingSource.Form,
                                ModelMetadata = ModelMetadataFactory.CreateForType(typeof(TestDto))
                            },
                            new ApiParameterDescription()
                            {
                                Name = "param2",
                                Source = BindingSource.Form,
                                ModelMetadata = ModelMetadataFactory.CreateForType(typeof(TypeWithDefaultAttributeOnEnum))
                            }
                        ]),
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task GetSwagger_GenerateConsumesSchemas_ForProvidedOpenApiOperationWithIFormFile()
    {
        var methodInfo = typeof(FakeController).GetMethod(nameof(FakeController.ActionWithConsumesAttribute));
        var actionDescriptor = new ActionDescriptor
        {
            EndpointMetadata =
            [
                new OpenApiOperation
                    {
                        OperationId = "OperationIdSetInMetadata",
                        RequestBody = new OpenApiRequestBody()
                        {
                            Content = new Dictionary<string, IOpenApiMediaType>
                            {
                                ["application/someMediaType"] = new OpenApiMediaType()
                            }
                        }
                    }
            ],
            RouteValues = new Dictionary<string, string>
            {
                ["controller"] = methodInfo.DeclaringType.Name.Replace("Controller", string.Empty)
            }
        };
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create(
                        actionDescriptor,
                        methodInfo,
                        groupName: "v1",
                        httpMethod: "POST",
                        relativePath: "resource",
                        parameterDescriptions:
                        [
                            new ApiParameterDescription()
                            {
                                Name = "param",
                                Source = BindingSource.Form,
                                ModelMetadata = ModelMetadataFactory.CreateForType(typeof(IFormFile))
                            }
                        ]),
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task GetSwagger_GenerateConsumesSchemas_ForProvidedOpenApiOperationWithIFormFileCollection()
    {
        var methodInfo = typeof(FakeController).GetMethod(nameof(FakeController.ActionWithConsumesAttribute));
        var actionDescriptor = new ActionDescriptor
        {
            EndpointMetadata =
            [
                new OpenApiOperation
                    {
                        OperationId = "OperationIdSetInMetadata",
                        RequestBody = new OpenApiRequestBody()
                        {
                            Content = new Dictionary<string, IOpenApiMediaType>
                            {
                                ["application/someMediaType"] = new OpenApiMediaType()
                            }
                        }
                    }
            ],
            RouteValues = new Dictionary<string, string>
            {
                ["controller"] = methodInfo.DeclaringType.Name.Replace("Controller", string.Empty)
            }
        };
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create(
                        actionDescriptor,
                        methodInfo,
                        groupName: "v1",
                        httpMethod: "POST",
                        relativePath: "resource",
                        parameterDescriptions:
                        [
                            new ApiParameterDescription()
                            {
                                Name = "param",
                                Source = BindingSource.Form,
                                ModelMetadata = ModelMetadataFactory.CreateForType(typeof(IFormFileCollection))
                            }
                        ]),
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task GetSwagger_GenerateConsumesSchemas_ForProvidedOpenApiOperationWithStringFromForm()
    {
        var methodInfo = typeof(FakeController).GetMethod(nameof(FakeController.ActionWithConsumesAttribute));
        var actionDescriptor = new ActionDescriptor
        {
            EndpointMetadata =
            [
                new OpenApiOperation
                    {
                        OperationId = "OperationIdSetInMetadata",
                        RequestBody = new OpenApiRequestBody()
                        {
                            Content = new Dictionary<string, IOpenApiMediaType>
                            {
                                ["application/someMediaType"] = new OpenApiMediaType()
                            }
                        }
                    }
            ],
            RouteValues = new Dictionary<string, string>
            {
                ["controller"] = methodInfo.DeclaringType.Name.Replace("Controller", string.Empty)
            }
        };
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create(
                        actionDescriptor,
                        methodInfo,
                        groupName: "v1",
                        httpMethod: "POST",
                        relativePath: "resource",
                        parameterDescriptions:
                        [
                            new ApiParameterDescription()
                            {
                                Name = "param",
                                Source = BindingSource.Form,
                                ModelMetadata = ModelMetadataFactory.CreateForType(typeof(string))
                            }
                        ]),
            ]
        );

        var document = subject.GetSwagger("v1");

        await Verify(document);
    }

    [Fact]
    public async Task GenerateSchema_CustomResolver_OptionOfString_RendersCorrectly()
    {
        var generatorOptions = new SchemaGeneratorOptions
        {
            // We enable NRT so we can verify the underlying nullability.
            SupportNonNullableReferenceTypes = true
        };
        var subject = new SchemaGenerator(
            generatorOptions,
            new OptionalValueDataContractResolver(
                new JsonSerializerDataContractResolver(new JsonSerializerOptions(), generatorOptions),
                generatorOptions));
        var schemaRepository = new SchemaRepository();

        subject.GenerateSchema(typeof(TypeWithOptionProperty), schemaRepository);

        var document = new OpenApiDocument
        {
            Components = new OpenApiComponents
            {
                Schemas = schemaRepository.Schemas
            }
        };

        await Verify(document, OpenApiSpecVersion.OpenApi3_1);
    }

    [Theory]
    [InlineData(OpenApiSpecVersion.OpenApi3_0)]
    [InlineData(OpenApiSpecVersion.OpenApi3_2)]
    public async Task GetSwagger_AdditionalOperations_RenderCorrectly(OpenApiSpecVersion version)
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithNoParameters), groupName: "v1", httpMethod: "GET", relativePath: "resource"),

                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithNoParameters), groupName: "v1", httpMethod: "QUERY", relativePath: "resource"),

                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithNoParameters), groupName: "v1", httpMethod: "PURGE", relativePath: "resource"),
            ],
            options: new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo>
                {
                    ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" }
                }
            }
        );

        var document = subject.GetSwagger("v1");

        await Verifier.Verify(ToJson(document, version))
                      .UseDirectory(SnapshotsDirectory)
                      .UseParameters(version);
    }

    [Fact]
    public async Task GenerateSchema_UseAllOfForInheritance_SkipsOpenGenericSubTypes()
    {
        var generatorOptions = new SchemaGeneratorOptions { UseAllOfForInheritance = true };
        var subject = new SchemaGenerator(
            generatorOptions,
            new JsonSerializerDataContractResolver(new JsonSerializerOptions(), generatorOptions));
        var schemaRepository = new SchemaRepository();

        subject.GenerateSchema(typeof(GenericSubTypesBaseType), schemaRepository);

        var document = new OpenApiDocument
        {
            Components = new OpenApiComponents
            {
                Schemas = schemaRepository.Schemas
            }
        };

        await Verify(document);
    }

    private static SwaggerGenerator Subject(
            IEnumerable<ApiDescription> apiDescriptions,
            SwaggerGeneratorOptions options = null,
            IEnumerable<AuthenticationScheme> authenticationSchemes = null,
            List<ISchemaFilter> schemaFilters = null,
            Action<SchemaGeneratorOptions> configureSchemaGeneratorOptions = null)
    {
        var schemaGeneratorOptions = new SchemaGeneratorOptions() { SchemaFilters = schemaFilters ?? [] };
        configureSchemaGeneratorOptions?.Invoke(schemaGeneratorOptions);

        return new SwaggerGenerator(
            options ?? DefaultOptions,
            new FakeApiDescriptionGroupCollectionProvider(apiDescriptions),
            new SchemaGenerator(schemaGeneratorOptions, new JsonSerializerDataContractResolver(new JsonSerializerOptions(), schemaGeneratorOptions)),
            new FakeAuthenticationSchemeProvider(authenticationSchemes ?? [])
        );
    }

    private static readonly SwaggerGeneratorOptions DefaultOptions = new()
    {
        SwaggerDocs = new Dictionary<string, OpenApiInfo>
        {
            ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" }
        }
    };

    private static string ToJson(
        OpenApiDocument document,
        OpenApiSpecVersion version = OpenApiSpecVersion.OpenApi3_0)
    {
        using var stringWriter = new StringWriter();
        var jsonWriter = new OpenApiJsonWriter(stringWriter);

        document.SerializeAs(version, jsonWriter);

        return NormalizeLineBreaks(stringWriter.ToString());
    }

    private static async Task Verify(
        OpenApiDocument document,
        OpenApiSpecVersion version = OpenApiSpecVersion.OpenApi3_0)
    {
        await Verifier.Verify(ToJson(document, version))
                      .UseDirectory($"snapshots/{Environment.Version.Major}_{Environment.Version.Minor}");
    }

    private static string NormalizeLineBreaks(string swagger)
        => UnixNewLineRegex().Replace(swagger, "\\r\\n");

    [GeneratedRegex(@"(?<!\\r)\\n")]
    private static partial Regex UnixNewLineRegex();
}
