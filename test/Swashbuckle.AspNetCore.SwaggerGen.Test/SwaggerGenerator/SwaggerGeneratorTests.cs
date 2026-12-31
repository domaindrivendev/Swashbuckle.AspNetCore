using System.Reflection;
using System.Text.Json;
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
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.Swagger;
using Swashbuckle.AspNetCore.SwaggerGen.Test.Fixtures;
using Swashbuckle.AspNetCore.TestSupport;

namespace Swashbuckle.AspNetCore.SwaggerGen.Test;

public class SwaggerGeneratorTests
{
    [Fact]
    public void GetSwagger_GeneratesSwaggerDocument_ForApiDescriptionsWithMatchingGroupName()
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
                    ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" },
                    ["v2"] = new OpenApiInfo { Version = "V2", Title = "Test API 2" },
                }
            }
        );

        var provider = Assert.IsType<ISwaggerDocumentMetadataProvider>(subject, exactMatch: false);
        var documentNames = provider.GetDocumentNames();
        Assert.Equal(["v1", "v2"], documentNames);

        var document = subject.GetSwagger("v1");

        Assert.Equal("V1", document.Info.Version);
        Assert.Equal("Test API", document.Info.Title);
        Assert.Equal(["/resource"], [.. document.Paths.Keys]);
        Assert.Equal([HttpMethod.Post, HttpMethod.Get], document.Paths["/resource"].Operations.Keys);
        Assert.Equal(2, document.Paths["/resource"].Operations.Count);

        var documentV2 = subject.GetSwagger("v2");
        Assert.Equal("V2", documentV2.Info.Version);
        Assert.Equal("Test API 2", documentV2.Info.Title);
        Assert.Equal(["/resource"], [.. documentV2.Paths.Keys]);
        Assert.Equal([HttpMethod.Post], documentV2.Paths["/resource"].Operations.Keys);
        Assert.Single(documentV2.Paths["/resource"].Operations);
    }

    [Theory]
    [InlineData("resources/{id}", "/resources/{id}")]
    [InlineData("resources;secondary={secondary}", "/resources;secondary={secondary}")]
    [InlineData("resources:deposit", "/resources:deposit")]
    [InlineData("{category}/{product?}/{sku}", "/{category}/{product}/{sku}")]
    [InlineData("{area=Home}/{controller:required}/{id=0:int}", "/{area}/{controller}/{id}")]
    [InlineData("{category}/product/{group?}", "/{category}/product/{group}")]
    [InlineData("{category:int}/product/{group:range(10, 20)?}", "/{category}/product/{group}")]
    [InlineData("{person:int}/{ssn:regex(^\\d{{3}}-\\d{{2}}-\\d{{4}}$)}", "/{person}/{ssn}")]
    [InlineData("{person:int}/{ssn:regex(^(?=.*kind)(?=.*good).*$)}", "/{person}/{ssn}")]
    public void GetSwagger_GeneratesSwaggerDocument_ForApiDescriptionsWithConstrainedRelativePaths(string path, string expectedPath)
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithNoParameters), groupName: "v1", httpMethod: "POST", relativePath: path),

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

        Assert.Equal("V1", document.Info.Version);
        Assert.Equal("Test API", document.Info.Title);
        var (actualPath, _) = Assert.Single(document.Paths);
        Assert.Equal(expectedPath, actualPath);
    }

    [Fact]
    public void GetSwagger_SetsOperationIdToNull_ByDefault()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithNoParameters), groupName: "v1", httpMethod: "POST", relativePath: "resource"),
            ]
        );

        var document = subject.GetSwagger("v1");

        Assert.Null(document.Paths["/resource"].Operations[HttpMethod.Post].OperationId);
    }

    [Fact]
    public void GetSwagger_SetsOperationIdToRouteName_IfActionHasRouteNameMetadata()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithRouteNameMetadata), groupName: "v1", httpMethod: "POST", relativePath: "resource"),
            ]
        );

        var document = subject.GetSwagger("v1");

        Assert.Equal("SomeRouteName", document.Paths["/resource"].Operations[HttpMethod.Post].OperationId);
    }

    [Fact]
    public void GetSwagger_SetsOperationIdToEndpointName_IfActionHasEndpointNameMetadata()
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

        Assert.Equal("SomeEndpointName", document.Paths["/resource"].Operations[HttpMethod.Post].OperationId);
    }

    [Fact]
    public void GetSwagger_UseProvidedOpenApiOperation_IfExistsInMetadata()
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

        Assert.Equal("OperationIdSetInMetadata", document.Paths["/resource"].Operations[HttpMethod.Post].OperationId);
        Assert.Equal("ParameterInMetadata", document.Paths["/resource"].Operations[HttpMethod.Post].Parameters[0].Name);
    }

    [Fact]
    public void GetSwagger_GenerateProducesSchemas_ForProvidedOpenApiOperation()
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

        Assert.Equal("OperationIdSetInMetadata", document.Paths["/resource"].Operations[HttpMethod.Post].OperationId);
        var content = Assert.Single(document.Paths["/resource"].Operations[HttpMethod.Post].Responses["200"].Content);
        Assert.Equal("application/someMediaType", content.Key);
        Assert.Null(content.Value.Schema.Type);
        var reference = Assert.IsType<OpenApiSchemaReference>(content.Value.Schema);
        Assert.Equal("TestDto", reference.Reference.Id);
    }

    [Fact]
    public void GetSwagger_GenerateConsumesSchemas_ForProvidedOpenApiOperationAndAppliesFilters()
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
                    },
                    Parameters =
                    [
                        new OpenApiParameter()
                        {
                            Name = "paramQuery",
                            In = ParameterLocation.Query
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
                        new ApiParameterDescription()
                        {
                            Name = "param",
                            Source = BindingSource.Body,
                            ModelMetadata = ModelMetadataFactory.CreateForType(typeof(TestDto))
                        },
                        new ApiParameterDescription()
                        {
                            Name ="paramQuery",
                            Source = BindingSource.Query,
                            ModelMetadata = ModelMetadataFactory.CreateForType(typeof(string)),
                            Type = typeof(string)
                        }
                    ]),
            ],
            options: new()
            {
                ParameterFilters = [new TestParameterFilter()],
                RequestBodyFilters = [new TestRequestBodyFilter()],
                SwaggerDocs = new Dictionary<string, OpenApiInfo>
                {
                    ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" }
                }
            }
        );

        var document = subject.GetSwagger("v1");

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        Assert.Equal("OperationIdSetInMetadata", operation.OperationId);
        var content = Assert.Single(operation.RequestBody.Content);
        Assert.Equal("application/someMediaType", content.Key);
        Assert.Null(content.Value.Schema.Type);
        var reference = Assert.IsType<OpenApiSchemaReference>(content.Value.Schema);
        Assert.Equal("TestDto", reference.Reference.Id);
        Assert.Equal(2, operation.RequestBody.Extensions.Count);

        Assert.Equal("bar", ((JsonNodeExtension)operation.RequestBody.Extensions["X-foo"]).Node.GetValue<string>());
        Assert.Equal("v1", ((JsonNodeExtension)operation.RequestBody.Extensions["X-docName"]).Node.GetValue<string>());

        Assert.NotEmpty(operation.Parameters);
        Assert.Equal("paramQuery", operation.Parameters[0].Name);
        Assert.Equal(2, operation.Parameters[0].Extensions.Count);

        Assert.Equal("bar", ((JsonNodeExtension)operation.Parameters[0].Extensions["X-foo"]).Node.GetValue<string>());
        Assert.Equal("v1", ((JsonNodeExtension)operation.Parameters[0].Extensions["X-docName"]).Node.GetValue<string>());
    }

    [Fact]
    public void GetSwagger_GenerateParametersSchemas_ForProvidedOpenApiOperation()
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

        Assert.Equal("OperationIdSetInMetadata", document.Paths["/resource"].Operations[HttpMethod.Post].OperationId);
        Assert.Equal("ParameterInMetadata", document.Paths["/resource"].Operations[HttpMethod.Post].Parameters[0].Name);
        Assert.NotNull(document.Paths["/resource"].Operations[HttpMethod.Post].Parameters[0].Schema);
        Assert.Equal(JsonSchemaTypes.String, document.Paths["/resource"].Operations[HttpMethod.Post].Parameters[0].Schema.Type);
    }

    [Fact]
    public void GetSwagger_GenerateParameterSchemas_ForProvidedOpenApiOperation_WhenQueryAndPathParametersShareSameName_QueryInMetadata()
    {
        var methodInfo = typeof(FakeController).GetMethod(nameof(FakeController.ActionWithParameter));
        var actionDescriptor = new ActionDescriptor
        {
            EndpointMetadata =
            [
                new OpenApiOperation
                {
                    Parameters =
                    [
                        new OpenApiParameter
                        {
                            Name = "id",
                            In = ParameterLocation.Query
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
                    relativePath: "resource/{id}",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "id",
                            Source = BindingSource.Path,
                            ModelMetadata = ModelMetadataFactory.CreateForType(typeof(int)),
                            Type = typeof(int)
                        },
                        new ApiParameterDescription
                        {
                            Name = "id",
                            Source = BindingSource.Query,
                            ModelMetadata = ModelMetadataFactory.CreateForType(typeof(string)),
                            Type = typeof(string)
                        }
                    ]),
            ]
        );

        var document = subject.GetSwagger("v1");

        var operation = document.Paths["/resource/{id}"].Operations[HttpMethod.Get];
        var parameter = Assert.Single(operation.Parameters);
        Assert.Equal("id", parameter.Name);
        Assert.Equal(ParameterLocation.Query, parameter.In);
        Assert.NotNull(parameter.Schema);
        Assert.Equal(JsonSchemaTypes.String, parameter.Schema.Type);
    }

    [Fact]
    public void GetSwagger_GenerateParameterSchemas_ForProvidedOpenApiOperation_WhenQueryAndPathParametersShareSameName_PathInMetadata()
    {
        var methodInfo = typeof(FakeController).GetMethod(nameof(FakeController.ActionWithParameter));
        var actionDescriptor = new ActionDescriptor
        {
            EndpointMetadata =
            [
                new OpenApiOperation
                {
                    Parameters =
                    [
                        new OpenApiParameter
                        {
                            Name = "id",
                            In = ParameterLocation.Path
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
                    relativePath: "resource/{id}",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "id",
                            Source = BindingSource.Path,
                            ModelMetadata = ModelMetadataFactory.CreateForType(typeof(int)),
                            Type = typeof(int)
                        },
                        new ApiParameterDescription
                        {
                            Name = "id",
                            Source = BindingSource.Query,
                            ModelMetadata = ModelMetadataFactory.CreateForType(typeof(string)),
                            Type = typeof(string)
                        }
                    ]),
            ]
        );

        var document = subject.GetSwagger("v1");

        var operation = document.Paths["/resource/{id}"].Operations[HttpMethod.Get];
        var parameter = Assert.Single(operation.Parameters);
        Assert.Equal("id", parameter.Name);
        Assert.Equal(ParameterLocation.Path, parameter.In);
        Assert.NotNull(parameter.Schema);
        Assert.Equal(JsonSchemaTypes.Integer, parameter.Schema.Type);
    }

    [Fact]
    public void GetSwagger_SetsOperationIdToNull_IfActionHasNoEndpointMetadata()
    {
        var methodInfo = typeof(FakeController).GetMethod(nameof(FakeController.ActionWithParameter));
        var actionDescriptor = new ActionDescriptor
        {
            EndpointMetadata = null,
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

        Assert.Null(document.Paths["/resource"].Operations[HttpMethod.Post].OperationId);
    }

    [Fact]
    public void GetSwagger_SetsDeprecated_IfActionHasObsoleteAttribute()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithObsoleteAttribute), groupName: "v1", httpMethod: "POST", relativePath: "resource"),
            ]
        );

        var document = subject.GetSwagger("v1");

        Assert.True(document.Paths["/resource"].Operations[HttpMethod.Post].Deprecated);
    }

    [Theory]
    [InlineData(nameof(BindingSource.Query), ParameterLocation.Query)]
    [InlineData(nameof(BindingSource.Header), ParameterLocation.Header)]
    [InlineData(nameof(BindingSource.Path), ParameterLocation.Path)]
    [InlineData(null, ParameterLocation.Query)]
    public void GetSwagger_GeneratesParameters_ForApiParametersThatAreNotBoundToBodyOrForm(
        string bindingSourceId,
        ParameterLocation expectedParameterLocation)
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

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        var parameter = Assert.Single(operation.Parameters);
        Assert.Equal(expectedParameterLocation, parameter.In);
    }

    [Fact]
    public void GetSwagger_IgnoresOperations_IfOperationHasSwaggerIgnoreAttribute()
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

        Assert.Empty(document.Paths);
    }

    [Fact]
    public void GetSwagger_IgnoresParameters_IfActionParameterHasBindNeverAttribute()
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

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        Assert.Empty(operation.Parameters);
    }

    [Fact]
    public void GetSwagger_IgnoresParameters_IfActionParameterHasSwaggerIgnoreAttribute()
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

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        Assert.Empty(operation.Parameters);
    }

    [Theory]
    [InlineData(nameof(FakeController.ActionWithAcceptFromHeaderParameter))]
    [InlineData(nameof(FakeController.ActionWithContentTypeFromHeaderParameter))]
    [InlineData(nameof(FakeController.ActionWithAuthorizationFromHeaderParameter))]
    public void GetSwagger_IgnoresParameters_IfActionParameterIsIllegalHeaderParameter(string action)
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

        var operation = document.Paths["/resource"].Operations[HttpMethod.Get];
        var parameter = Assert.Single(operation.Parameters);
        Assert.Equal("param", parameter.Name);
    }

    [Theory]
    [InlineData(nameof(FakeController.ActionWithAcceptFromHeaderParameter))]
    [InlineData(nameof(FakeController.ActionWithContentTypeFromHeaderParameter))]
    [InlineData(nameof(FakeController.ActionWithAuthorizationFromHeaderParameter))]
    public void GetSwagger_GenerateParametersSchemas_IfActionParameterIsIllegalHeaderParameterWithProvidedOpenApiOperation(string action)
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

        var operation = document.Paths["/resource"].Operations[HttpMethod.Get];
        Assert.Null(operation.Parameters.Single(p => p.Name == illegalParameterName).Schema);
        Assert.NotNull(operation.Parameters.Single(p => p.Name == "param").Schema);
    }

    [Fact]
    public void GetSwagger_SetsParameterRequired_IfApiParameterIsBoundToPath()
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

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        Assert.True(operation.Parameters.First().Required);
    }

    [Theory]
    [InlineData(nameof(FakeController.ActionWithParameter), false)]
    [InlineData(nameof(FakeController.ActionWithParameterWithRequiredAttribute), true)]
    [InlineData(nameof(FakeController.ActionWithParameterWithBindRequiredAttribute), true)]
    public void GetSwagger_SetsParameterRequired_IfActionParameterHasRequiredOrBindRequiredAttribute(
        string actionName,
        bool expectedRequired)
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create(
                    methodInfo: typeof(FakeController).GetMethod(actionName),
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

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        var parameter = Assert.Single(operation.Parameters);
        Assert.Equal(expectedRequired, parameter.Required);
    }

    [Fact]
    public void GetSwagger_SetsParameterRequired_IfActionParameterHasRequiredMember()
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

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        var parameter = Assert.Single(operation.Parameters);
        Assert.True(parameter.Required);
    }

    [Fact]
    public void GetSwagger_SetsParameterRequired_IfPropertyInheritedFromParentInterfaceHasRequiredAttribute()
    {
        var subject = Subject(
            apiDescriptions:
            [
                CreateInheritedInterfaceQueryApiDescription()
            ]
        );

        var document = subject.GetSwagger("v1");

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        var parameter = Assert.Single(operation.Parameters);
        Assert.Equal(nameof(FakeController.IParentQueryModel.ParentValue), parameter.Name);
        Assert.True(parameter.Required);
    }

    [Fact]
    public void GetSwagger_SetsParameterDescription_FromXmlCommentsOfPropertyInheritedFromParentInterface()
    {
        using var xml = File.OpenText(typeof(FakeController).Assembly.GetName().Name + ".xml");
        var members = XmlCommentsDocumentHelper.CreateMemberDictionary(new XPathDocument(xml));

        var subject = Subject(
            apiDescriptions:
            [
                CreateInheritedInterfaceQueryApiDescription()
            ],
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

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        var parameter = Assert.Single(operation.Parameters);
        Assert.Equal("The parent value.", parameter.Description);
    }

    private static ApiDescription CreateInheritedInterfaceQueryApiDescription()
    {
        var apiDescription = ApiDescriptionFactory.Create(
            methodInfo: typeof(FakeController).GetMethod(nameof(FakeController.ActionWithInheritedInterfaceQueryModel)),
            groupName: "v1",
            httpMethod: "POST",
            relativePath: "resource",
            parameterDescriptions:
            [
                new ApiParameterDescription
                {
                    Name = nameof(FakeController.IParentQueryModel.ParentValue),
                    Source = BindingSource.Query,
                    ModelMetadata = ModelMetadataFactory.CreateForProperty(
                        typeof(FakeController.IChildQueryModel),
                        nameof(FakeController.IParentQueryModel.ParentValue))
                }
            ]);

        apiDescription.ParameterDescriptions[0].ParameterDescriptor = apiDescription.ActionDescriptor.Parameters.Single();

        return apiDescription;
    }

    [Fact]
    public void GetSwagger_SupportsFromQueryParameter_WhenModelHidesBasePropertyWithDifferentType()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create(
                    methodInfo: typeof(FakeController).GetMethod(nameof(FakeController.ActionWithFromQueryHiddenPropertyModel)),
                    groupName: "v1",
                    httpMethod: "GET",
                    relativePath: "resource",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "code",
                            Source = BindingSource.Query,
                            ModelMetadata = ModelMetadataFactory.CreateForProperty(typeof(FakeController.QueryModelWithHiddenPropertyOfDifferentType), "Code")
                        }
                    ])
            ]
        );

        var document = subject.GetSwagger("v1");

        var operation = document.Paths["/resource"].Operations[HttpMethod.Get];
        var parameter = Assert.Single(operation.Parameters);
        Assert.Equal("code", parameter.Name);
        Assert.Equal(ParameterLocation.Query, parameter.In);
        Assert.Equal(JsonSchemaTypes.Integer, parameter.Schema.Type);
    }

    [Fact]
    public void GetSwagger_SupportsFromQueryParameter_WhenModelHidesBasePropertyWithSameType()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create(
                    methodInfo: typeof(FakeController).GetMethod(nameof(FakeController.ActionWithFromQuerySameTypeHiddenPropertyModel)),
                    groupName: "v1",
                    httpMethod: "GET",
                    relativePath: "resource",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "code",
                            Source = BindingSource.Query,
                            ModelMetadata = ModelMetadataFactory.CreateForProperty(typeof(FakeController.QueryModelWithHiddenPropertyOfSameType), "Code")
                        }
                    ])
            ]
        );

        var document = subject.GetSwagger("v1");

        var operation = document.Paths["/resource"].Operations[HttpMethod.Get];
        var parameter = Assert.Single(operation.Parameters);
        Assert.Equal("code", parameter.Name);
        Assert.Equal(ParameterLocation.Query, parameter.In);
        Assert.Equal(JsonSchemaTypes.String, parameter.Schema.Type);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GetSwagger_SetsParameterRequired_ForNonControllerActionDescriptor_IfApiParameterDescriptionForBodyIsRequired(bool isRequired)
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
            IsRequired = isRequired,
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

        Assert.Equal(isRequired, document.Paths["/resource"].Operations[HttpMethod.Post].RequestBody.Required);
    }

    [Fact]
    public void GetSwagger_SetsParameterTypeToString_IfApiParameterHasNoCorrespondingActionParameter()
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

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        var parameter = Assert.Single(operation.Parameters);
        Assert.Equal(JsonSchemaTypes.String, parameter.Schema.Type);
    }

    [Fact]
    public void GetSwagger_GeneratesRequestBody_ForFirstApiParameterThatIsBoundToBody()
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

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        Assert.NotNull(operation.RequestBody);
        Assert.Equal(["application/json"], operation.RequestBody.Content.Keys);
        var mediaType = operation.RequestBody.Content["application/json"];
        Assert.NotNull(mediaType.Schema);
    }

    [Theory]
    [InlineData(nameof(FakeController.ActionWithParameter), false)]
    [InlineData(nameof(FakeController.ActionWithParameterWithRequiredAttribute), true)]
    [InlineData(nameof(FakeController.ActionWithParameterWithBindRequiredAttribute), true)]
    public void GetSwagger_SetsRequestBodyRequired_IfActionParameterHasRequiredOrBindRequiredMetadata(
        string actionName,
        bool expectedRequired)
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create(
                    methodInfo: typeof(FakeController).GetMethod(actionName),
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

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        Assert.Equal(expectedRequired, operation.RequestBody.Required);
    }

    [Fact]
    public void GetSwagger_GeneratesRequestBody_ForApiParametersThatAreBoundToForm()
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

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        Assert.NotNull(operation.RequestBody);
        Assert.Equal(["multipart/form-data"], operation.RequestBody.Content.Keys);
        var mediaType = operation.RequestBody.Content["multipart/form-data"];
        Assert.NotNull(mediaType.Schema);
        Assert.Equal(["param1", "param2"], mediaType.Schema.Properties.Keys);
        Assert.NotNull(mediaType.Encoding);
    }

    [Theory]
    [InlineData("Body")]
    [InlineData("Form")]
    public void GetSwagger_SetsRequestBodyContentTypesFromAttribute_IfActionHasConsumesAttribute(
        string bindingSourceId)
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

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        Assert.Equal(["application/someMediaType"], operation.RequestBody.Content.Keys);
    }

    [Fact]
    public void GetSwagger_GeneratesResponses_ForSupportedResponseTypes()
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

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        Assert.Equal(["200", "400", "422", "default"], operation.Responses.Keys);
        var response200 = operation.Responses["200"];
        Assert.Equal("OK", response200.Description);
        Assert.Equal(["application/json"], response200.Content.Keys);
        var response400 = operation.Responses["400"];
        Assert.Equal("Bad Request", response400.Description);
        Assert.Empty(response400.Content.Keys);
        var response422 = operation.Responses["422"];
        Assert.Equal("Unprocessable Content", response422.Description);
        Assert.Empty(response422.Content.Keys);
        var responseDefault = operation.Responses["default"];
        Assert.Equal("Error", responseDefault.Description);
        Assert.Empty(responseDefault.Content.Keys);
    }

    [Fact]
    public void GetSwagger_MergesMultipleResponseTypesForSameStatusCode_IntoAnyOf()
    {
        var apiDescription = ApiDescriptionFactory.Create<FakeController>(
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
                    Type = typeof(TestDto),
                },
                new ApiResponseType
                {
                    ApiResponseFormats = [new ApiResponseFormat { MediaType = "application/json" }],
                    StatusCode = 200,
                    Type = typeof(int),
                },
            ]);

        // Fall back to the explicit Type rather than the action's return type
        foreach (var responseType in apiDescription.SupportedResponseTypes)
        {
            responseType.ModelMetadata = null;
        }

        var subject = Subject(apiDescriptions: [apiDescription]);

        var document = subject.GetSwagger("v1");

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        Assert.Equal(["200"], operation.Responses.Keys);

        var content = Assert.Single(operation.Responses["200"].Content);
        Assert.Equal("application/json", content.Key);

        var schema = content.Value.Schema;
        Assert.NotNull(schema.AnyOf);
        Assert.Equal(2, schema.AnyOf.Count);
        Assert.IsType<OpenApiSchemaReference>(schema.AnyOf[0]);
        Assert.Equal(JsonSchemaTypes.Integer, schema.AnyOf[1].Type);
    }

    [Fact]
    public void GetSwagger_DeduplicatesResponseSchemas_WhenSameTypeReportedForStatusCode()
    {
        var apiDescription = ApiDescriptionFactory.Create<FakeController>(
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
                    Type = typeof(TestDto),
                },
                new ApiResponseType
                {
                    ApiResponseFormats = [new ApiResponseFormat { MediaType = "application/json" }],
                    StatusCode = 200,
                    Type = typeof(TestDto),
                },
            ]);

        foreach (var responseType in apiDescription.SupportedResponseTypes)
        {
            responseType.ModelMetadata = null;
        }

        var subject = Subject(apiDescriptions: [apiDescription]);

        var document = subject.GetSwagger("v1");

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        var content = Assert.Single(operation.Responses["200"].Content);

        var schema = content.Value.Schema;
        Assert.Null(schema.AnyOf);
        Assert.IsType<OpenApiSchemaReference>(schema);
    }

    [Fact]
    public void GetSwagger_IgnoresTypelessResponses_WhenMergingResponseTypesForStatusCode()
    {
        var apiDescription = ApiDescriptionFactory.Create<FakeController>(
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
                    Type = typeof(TestDto),
                },
                new ApiResponseType
                {
                    StatusCode = 200,
                    Type = typeof(void),
                },
            ]);

        foreach (var responseType in apiDescription.SupportedResponseTypes)
        {
            responseType.ModelMetadata = null;
        }

        var subject = Subject(apiDescriptions: [apiDescription]);

        var document = subject.GetSwagger("v1");

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        var content = Assert.Single(operation.Responses["200"].Content);

        // The typeless (void) response contributes no schema, so no anyOf is produced.
        var schema = content.Value.Schema;
        Assert.Null(schema.AnyOf);
        Assert.IsType<OpenApiSchemaReference>(schema);
    }

    [Fact]
    public void GetSwagger_PassesResponseTypeToSchemaFilters_IfActionReturnsAsyncEnumerable()
    {
        var schemaFilter = new RecordingSchemaFilter();
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithAsyncEnumerableReturnValue),
                    groupName: "v1",
                    httpMethod: "GET",
                    relativePath: "resource",
                    supportedResponseTypes:
                    [
                        new ApiResponseType
                        {
                            ApiResponseFormats = [new ApiResponseFormat { MediaType = "application/json" }],
                            StatusCode = 200,
                        }
                    ])
            ],
            schemaFilters: [schemaFilter]
        );

        var document = subject.GetSwagger("v1");

        var schema = document.Paths["/resource"].Operations[HttpMethod.Get].Responses["200"].Content["application/json"].Schema;
        Assert.Equal(JsonSchemaTypes.Array, schema.Type);
        var itemsSchema = Assert.IsType<OpenApiSchemaReference>(schema.Items);
        Assert.Equal("TestDto", itemsSchema.Reference.Id);
        Assert.Equal(typeof(IAsyncEnumerable<TestDto>), schemaFilter.ContextTypes[schema]);
    }

    [Theory]
    [InlineData(typeof(IAsyncEnumerable<TestDto>))]
    [InlineData(typeof(IAsyncEnumerable<>))]
    public void GetSwagger_UsesCustomTypeMapping_IfActionReturnsAsyncEnumerable(Type mappingType)
    {
        var schemaFilter = new RecordingSchemaFilter();
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithAsyncEnumerableReturnValue),
                    groupName: "v1",
                    httpMethod: "GET",
                    relativePath: "resource",
                    supportedResponseTypes:
                    [
                        new ApiResponseType
                        {
                            ApiResponseFormats = [new ApiResponseFormat { MediaType = "application/json" }],
                            StatusCode = 200,
                        }
                    ])
            ],
            schemaFilters: [schemaFilter],
            customTypeMappings: new Dictionary<Type, Func<IOpenApiSchema>>
            {
                [mappingType] = () => new OpenApiSchema { Type = JsonSchemaTypes.String }
            }
        );

        var document = subject.GetSwagger("v1");

        var schema = document.Paths["/resource"].Operations[HttpMethod.Get].Responses["200"].Content["application/json"].Schema;
        Assert.Equal(JsonSchemaTypes.String, schema.Type);
        Assert.Equal(typeof(IAsyncEnumerable<TestDto>), schemaFilter.ContextTypes[schema]);
        Assert.DoesNotContain("TestDto", document.Components.Schemas.Keys);
    }

    [Fact]
    public void GetSwagger_PassesResponseTypeToCustomSchemaGenerator_IfActionReturnsAsyncEnumerable()
    {
        var schemaGenerator = new RecordingSchemaGenerator(
            new SchemaGenerator(new SchemaGeneratorOptions(), new JsonSerializerDataContractResolver(new JsonSerializerOptions())));

        var subject = new SwaggerGenerator(
            DefaultOptions,
            new FakeApiDescriptionGroupCollectionProvider(
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithAsyncEnumerableReturnValue),
                    groupName: "v1",
                    httpMethod: "GET",
                    relativePath: "resource",
                    supportedResponseTypes:
                    [
                        new ApiResponseType
                        {
                            ApiResponseFormats = [new ApiResponseFormat { MediaType = "application/json" }],
                            StatusCode = 200,
                        }
                    ])
            ]),
            schemaGenerator);

        var document = subject.GetSwagger("v1");

        var schema = document.Paths["/resource"].Operations[HttpMethod.Get].Responses["200"].Content["application/json"].Schema;
        var generated = Assert.Single(schemaGenerator.GeneratedSchemas);
        Assert.Equal(typeof(IAsyncEnumerable<TestDto>), generated.Type);
        Assert.Same(generated.Schema, schema);
    }

    [Theory]
    [InlineData(nameof(FakeController.ActionWithReturnValue), typeof(int))]
    [InlineData(nameof(FakeController.ActionWithAsyncEnumerableReturnValue), typeof(IAsyncEnumerable<TestDto>))]
    public void GetSwagger_UsesReimplementedSchemaGenerator_ForResponseSchema(string actionName, Type responseType)
    {
        var schemaGenerator = new ReimplementingSchemaGenerator(
            new SchemaGeneratorOptions(), new JsonSerializerDataContractResolver(new JsonSerializerOptions()));

        var subject = new SwaggerGenerator(
            DefaultOptions,
            new FakeApiDescriptionGroupCollectionProvider(
            [
                ApiDescriptionFactory.Create<FakeController>(
                    _ => actionName,
                    groupName: "v1",
                    httpMethod: "GET",
                    relativePath: "resource",
                    supportedResponseTypes:
                    [
                        new ApiResponseType
                        {
                            ApiResponseFormats = [new ApiResponseFormat { MediaType = "application/json" }],
                            StatusCode = 200,
                        }
                    ])
            ]),
            schemaGenerator);

        var document = subject.GetSwagger("v1");

        var schema = document.Paths["/resource"].Operations[HttpMethod.Get].Responses["200"].Content["application/json"].Schema;
        var generated = Assert.Single(schemaGenerator.GeneratedSchemas);
        Assert.Equal(responseType, generated.Type);
        Assert.Same(generated.Schema, schema);
    }

    [Fact]
    public void GetSwagger_ThrowsSwaggerGeneratorException_IfResponseSchemaCannotBeGenerated()
    {
        var mappingException = new InvalidOperationException("Mapping failed");
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithAsyncEnumerableReturnValue),
                    groupName: "v1",
                    httpMethod: "GET",
                    relativePath: "resource",
                    supportedResponseTypes:
                    [
                        new ApiResponseType
                        {
                            ApiResponseFormats = [new ApiResponseFormat { MediaType = "application/json" }],
                            StatusCode = 200,
                        }
                    ])
            ],
            customTypeMappings: new Dictionary<Type, Func<IOpenApiSchema>>
            {
                [typeof(IAsyncEnumerable<TestDto>)] = () => throw mappingException
            }
        );

        var exception = Assert.Throws<SwaggerGeneratorException>(() => subject.GetSwagger("v1"));
        var schemaException = Assert.IsType<SwaggerGeneratorException>(exception.InnerException);
        Assert.Equal(
            "Failed to generate schema for type - System.Collections.Generic.IAsyncEnumerable`1[Swashbuckle.AspNetCore.SwaggerGen.Test.TestDto]. See inner exception",
            schemaException.Message);
        Assert.Same(mappingException, schemaException.InnerException);
    }

    [Fact]
    public void GetSwagger_SetsResponseContentType_WhenActionHasFileResult()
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

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        var content = operation.Responses["200"].Content.FirstOrDefault();
        Assert.Equal("application/zip", content.Key);
        Assert.Equal("binary", content.Value.Schema.Format);
        Assert.Equal(JsonSchemaTypes.String, content.Value.Schema.Type);
    }

    [Fact]
    public void GetSwagger_SetsResponseContentTypesFromAttribute_IfActionHasProducesAttribute()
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

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        Assert.Equal(["application/someMediaType"], operation.Responses["200"].Content.Keys);
    }

    [Fact]
    public void GetSwagger_ThrowsUnknownSwaggerDocumentException_IfProvidedDocumentNameNotRegistered()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithNoParameters), groupName: "v1", httpMethod: "POST", relativePath: "resource"),
            ]
        );

        var exception = Assert.Throws<UnknownSwaggerDocument>(() => subject.GetSwagger("v2"));
        Assert.Equal(
            "Unknown Swagger document - \"v2\". Known Swagger documents: \"v1\"",
            exception.Message);
    }

    [Fact]
    public void GetSwagger_ThrowsSwaggerGeneratorException_IfActionHasNoHttpBinding()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithNoParameters), groupName: "v1", httpMethod: null, relativePath: "resource")
            ]
        );

        var exception = Assert.Throws<SwaggerGeneratorException>(() => subject.GetSwagger("v1"));
        Assert.Equal(
            "Ambiguous HTTP method for action - Swashbuckle.AspNetCore.SwaggerGen.Test.FakeController.ActionWithNoParameters (Swashbuckle.AspNetCore.SwaggerGen.Test). " +
            "Actions require an explicit HttpMethod binding for Swagger/OpenAPI 3.0",
            exception.Message);
    }

    [Fact]
    public void GetSwagger_ThrowsSwaggerGeneratorException_IfActionsHaveConflictingHttpMethodAndPath()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithNoParameters), groupName: "v1", httpMethod: "POST", relativePath: "resource"),

                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithNoParameters), groupName: "v1", httpMethod: "POST", relativePath: "resource")
            ]
        );

        var exception = Assert.Throws<SwaggerGeneratorException>(() => subject.GetSwagger("v1"));
        Assert.Equal(
            "Conflicting method/path combination \"POST resource\" for actions - " +
            "Swashbuckle.AspNetCore.SwaggerGen.Test.FakeController.ActionWithNoParameters (Swashbuckle.AspNetCore.SwaggerGen.Test), " +
            "Swashbuckle.AspNetCore.SwaggerGen.Test.FakeController.ActionWithNoParameters (Swashbuckle.AspNetCore.SwaggerGen.Test). " +
            "Actions require a unique method/path combination for Swagger/OpenAPI 2.0 and 3.0. Use ConflictingActionsResolver as a workaround or provide your own implementation of PathGroupSelector.",
            exception.Message);
    }

    [Fact]
    public void GetSwagger_ThrowsSwaggerGeneratorException_IfActionsHaveConflictingHttpMethodAndPathWithDifferentParameters()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithNoParameters), groupName: "v1", httpMethod: "GET", relativePath: "resource"),

                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithIntFromQueryParameter), groupName: "v1", httpMethod: "GET", relativePath: "resource",
                    [
                        new()
                        {
                            Name = "id",
                            Source = BindingSource.Query,
                        }
                    ]),
            ]
        );

        var exception = Assert.Throws<SwaggerGeneratorException>(() => subject.GetSwagger("v1"));
        Assert.Equal(
            "Conflicting method/path combination \"GET resource\" for actions - " +
            "Swashbuckle.AspNetCore.SwaggerGen.Test.FakeController.ActionWithNoParameters (Swashbuckle.AspNetCore.SwaggerGen.Test), " +
            "Swashbuckle.AspNetCore.SwaggerGen.Test.FakeController.ActionWithIntFromQueryParameter (Swashbuckle.AspNetCore.SwaggerGen.Test). " +
            "Actions require a unique method/path combination for Swagger/OpenAPI 2.0 and 3.0. Use ConflictingActionsResolver as a workaround or provide your own implementation of PathGroupSelector.",
            exception.Message);
    }

    [Fact]
    public void GetSwagger_MergesRequestBodyContent_WhenActionsAreDisambiguatedByConsumesAttribute()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionConsumingForm),
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "form",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "param",
                            Source = BindingSource.Form,
                        }
                    ]),

                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionConsumingJsonBody),
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "form",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "param",
                            Source = BindingSource.Body,
                        }
                    ]),
            ]
        );

        var document = subject.GetSwagger("v1");

        var operation = document.Paths["/form"].Operations[HttpMethod.Post];
        Assert.NotNull(operation.RequestBody);
        Assert.Equal(
            ["application/x-www-form-urlencoded", "multipart/form-data", "application/json"],
            operation.RequestBody.Content.Keys);
        Assert.NotNull(operation.RequestBody.Content["application/x-www-form-urlencoded"].Schema);
        Assert.NotNull(operation.RequestBody.Content["multipart/form-data"].Schema);
        Assert.NotNull(operation.RequestBody.Content["application/json"].Schema);
    }

    [Fact]
    public async Task GetSwaggerAsync_MergesRequestBodyContent_WhenActionsAreDisambiguatedByConsumesAttribute()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionConsumingForm),
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "form",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "param",
                            Source = BindingSource.Form,
                        }
                    ]),

                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionConsumingJsonBody),
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "form",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "param",
                            Source = BindingSource.Body,
                        }
                    ]),
            ]
        );

        var document = await subject.GetSwaggerAsync("v1");

        var operation = document.Paths["/form"].Operations[HttpMethod.Post];
        Assert.NotNull(operation.RequestBody);
        Assert.Equal(
            ["application/x-www-form-urlencoded", "multipart/form-data", "application/json"],
            operation.RequestBody.Content.Keys);
    }

    [Fact]
    public void GetSwagger_ThrowsSwaggerGeneratorException_IfConsumesActionsHaveOverlappingMediaTypes()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionConsumingJsonBody),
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
                    ]),

                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionConsumingJsonBodyWithInt),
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
                    ]),
            ]
        );

        var exception = Assert.Throws<SwaggerGeneratorException>(() => subject.GetSwagger("v1"));
        Assert.Equal(
            "Conflicting method/path combination \"POST resource\" for actions - " +
            "Swashbuckle.AspNetCore.SwaggerGen.Test.FakeController.ActionConsumingJsonBody (Swashbuckle.AspNetCore.SwaggerGen.Test), " +
            "Swashbuckle.AspNetCore.SwaggerGen.Test.FakeController.ActionConsumingJsonBodyWithInt (Swashbuckle.AspNetCore.SwaggerGen.Test). " +
            "Actions require a unique method/path combination for Swagger/OpenAPI 2.0 and 3.0. Use ConflictingActionsResolver as a workaround or provide your own implementation of PathGroupSelector.",
            exception.Message);
    }

    [Fact]
    public void GetSwagger_ThrowsSwaggerGeneratorException_IfOnlyOneConflictingActionHasConsumesAttribute()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionConsumingJsonBody),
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
                    ]),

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
                            Source = BindingSource.Body,
                        }
                    ]),
            ]
        );

        var exception = Assert.Throws<SwaggerGeneratorException>(() => subject.GetSwagger("v1"));
        Assert.Equal(
            "Conflicting method/path combination \"POST resource\" for actions - " +
            "Swashbuckle.AspNetCore.SwaggerGen.Test.FakeController.ActionConsumingJsonBody (Swashbuckle.AspNetCore.SwaggerGen.Test), " +
            "Swashbuckle.AspNetCore.SwaggerGen.Test.FakeController.ActionWithParameter (Swashbuckle.AspNetCore.SwaggerGen.Test). " +
            "Actions require a unique method/path combination for Swagger/OpenAPI 2.0 and 3.0. Use ConflictingActionsResolver as a workaround or provide your own implementation of PathGroupSelector.",
            exception.Message);
    }

    [Fact]
    public void GetSwagger_MergesParametersAndResponses_WhenActionsAreDisambiguatedByConsumesAttribute()
    {
        var subject = Subject(apiDescriptions: CreateConsumesDisambiguatedDescriptionsWithDistinctContracts());

        var document = subject.GetSwagger("v1");

        AssertMergedConsumesOperationContracts(document.Paths["/form"].Operations[HttpMethod.Post]);
    }

    [Fact]
    public async Task GetSwaggerAsync_MergesParametersAndResponses_WhenActionsAreDisambiguatedByConsumesAttribute()
    {
        var subject = Subject(apiDescriptions: CreateConsumesDisambiguatedDescriptionsWithDistinctContracts());

        var document = await subject.GetSwaggerAsync("v1");

        AssertMergedConsumesOperationContracts(document.Paths["/form"].Operations[HttpMethod.Post]);
    }

    [Fact]
    public void GetSwagger_ThrowsSwaggerGeneratorException_IfConsumesMediaTypesOverlapAfterIgnoringParameters()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionConsumingJsonBody),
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
                    ]),

                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionConsumingJsonUtf8Body),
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
                    ]),
            ]
        );

        var exception = Assert.Throws<SwaggerGeneratorException>(() => subject.GetSwagger("v1"));
        Assert.Equal(
            "Conflicting method/path combination \"POST resource\" for actions - " +
            "Swashbuckle.AspNetCore.SwaggerGen.Test.FakeController.ActionConsumingJsonBody (Swashbuckle.AspNetCore.SwaggerGen.Test), " +
            "Swashbuckle.AspNetCore.SwaggerGen.Test.FakeController.ActionConsumingJsonUtf8Body (Swashbuckle.AspNetCore.SwaggerGen.Test). " +
            "Actions require a unique method/path combination for Swagger/OpenAPI 2.0 and 3.0. Use ConflictingActionsResolver as a workaround or provide your own implementation of PathGroupSelector.",
            exception.Message);
    }

    [Fact]
    public void GetSwagger_HonorsConflictingActionsResolver_WhenConsumesActionsCouldOtherwiseBeMerged()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionConsumingForm),
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "form",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "param",
                            Source = BindingSource.Form,
                        }
                    ]),

                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionConsumingJsonBody),
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "form",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "param",
                            Source = BindingSource.Body,
                        }
                    ]),
            ],
            options: new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo>
                {
                    ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" }
                },
                ConflictingActionsResolver = (apiDescriptions) => apiDescriptions.Last()
            }
        );

        var document = subject.GetSwagger("v1");

        var operation = document.Paths["/form"].Operations[HttpMethod.Post];
        Assert.NotNull(operation.RequestBody);
        Assert.Equal(["application/json"], operation.RequestBody.Content.Keys);
    }

    [Fact]
    public void GetSwagger_MergesRequestBodyContent_WhenActionConsumesOverridesControllerConsumes()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeControllerWithConsumesAttribute>(
                    c => nameof(c.ActionConsumingForm),
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "form",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "param",
                            Source = BindingSource.Form,
                        }
                    ]),

                ApiDescriptionFactory.Create<FakeControllerWithConsumesAttribute>(
                    c => nameof(c.ActionConsumingJsonBody),
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "form",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "param",
                            Source = BindingSource.Body,
                        }
                    ]),
            ]
        );

        var document = subject.GetSwagger("v1");

        var operation = document.Paths["/form"].Operations[HttpMethod.Post];
        Assert.NotNull(operation.RequestBody);
        Assert.Equal(
            ["application/x-www-form-urlencoded", "multipart/form-data", "application/json"],
            operation.RequestBody.Content.Keys);
        Assert.DoesNotContain("application/xml", operation.RequestBody.Content.Keys);
    }

    [Fact]
    public void GetSwagger_UsesActionConsumesAttribute_WhenActionOverridesControllerConsumes()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeControllerWithConsumesAttribute>(
                    c => nameof(c.ActionConsumingJsonBody),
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
                    ])
            ]
        );

        var document = subject.GetSwagger("v1");

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        Assert.Equal(["application/json"], operation.RequestBody.Content.Keys);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GetSwagger_SetsMergedRequestBodyRequired_OnlyWhenAllConsumesVariantsRequireBody(bool requiredVariantFirst)
    {
        var requiredDescription = ApiDescriptionFactory.Create<FakeController>(
            c => nameof(c.ActionConsumingRequiredJsonBody),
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
            ]);

        var optionalDescription = ApiDescriptionFactory.Create<FakeController>(
            c => nameof(c.ActionConsumingXmlBody),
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
            ]);

        var subject = Subject(
            apiDescriptions: requiredVariantFirst
                ? [requiredDescription, optionalDescription]
                : [optionalDescription, requiredDescription]
        );

        var document = subject.GetSwagger("v1");

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        Assert.NotNull(operation.RequestBody);
        Assert.Equal(["application/json", "application/xml"], operation.RequestBody.Content.Keys.OrderBy((key) => key, StringComparer.Ordinal));
        Assert.False(operation.RequestBody.Required);
    }

    [Fact]
    public void GetSwagger_SetsMergedRequestBodyRequired_WhenAllConsumesVariantsRequireBody()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionConsumingRequiredJsonBody),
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
                    ]),

                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionConsumingRequiredXmlBody),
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
                    ]),
            ]
        );

        var document = subject.GetSwagger("v1");

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        Assert.NotNull(operation.RequestBody);
        Assert.True(operation.RequestBody.Required);
    }

    [Fact]
    public void GetSwagger_SupportsOption_IgnoreObsoleteActions()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithNoParameters), groupName: "v1", httpMethod: "POST", relativePath: "resource"),

                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithObsoleteAttribute), groupName: "v1", httpMethod: "GET", relativePath: "resource")
            ],
            options: new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo>
                {
                    ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" }
                },
                IgnoreObsoleteActions = true
            }
        );

        var document = subject.GetSwagger("v1");

        Assert.Equal(["/resource"], [.. document.Paths.Keys]);
        Assert.Equal([HttpMethod.Post], document.Paths["/resource"].Operations.Keys);
        Assert.Single(document.Paths["/resource"].Operations);
    }

    [Fact]
    public void GetSwagger_SupportsOption_SortKeySelector()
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

        Assert.Equal(["/resource1", "/resource2", "/resource3"], [.. document.Paths.Keys]);
        Assert.Single(document.Paths["/resource1"].Operations);
        Assert.Single(document.Paths["/resource2"].Operations);
        Assert.Single(document.Paths["/resource3"].Operations);
    }

    [Fact]
    public void GetSwagger_SupportsOption_TagSelector()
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

        Assert.Equal(["resource"], [.. document.Paths["/resource"].Operations[HttpMethod.Post].Tags?.Select(t => t.Reference.Id)]);
    }

    [Fact]
    public void GetSwagger_CanReadTagsFromMetadata()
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

        Assert.Equal(["Some", "Tags", "Here"], [.. document.Paths["/resource"].Operations[HttpMethod.Post].Tags?.Select(t => t.Reference.Id)]);
    }

    [Fact]
    public void GetSwagger_DoesNotThrow_WhenTagsMetadataIsEmpty()
    {
        var methodInfo = typeof(FakeController).GetMethod(nameof(FakeController.ActionWithParameter));
        var actionDescriptor = new ActionDescriptor
        {
            EndpointMetadata = [new TagsAttribute()],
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

        Assert.Equal(["/resource"], [.. document.Paths.Keys]);
        Assert.Single(document.Paths["/resource"].Operations);
        Assert.Empty(document.Paths["/resource"].Operations[HttpMethod.Post].Tags);
    }

    [Fact]
    public void GetSwagger_CanReadEndpointSummaryFromMetadata()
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

        Assert.Equal("A Test Summary", document.Paths["/resource"].Operations[HttpMethod.Post].Summary);
    }

    [Fact]
    public void GetSwagger_CanReadEndpointDescriptionFromMetadata()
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

        Assert.Equal("A Test Description", document.Paths["/resource"].Operations[HttpMethod.Post].Description);
    }

    [Fact]
    public void GetSwagger_SupportsOption_ConflictingActionsResolver()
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

        Assert.Equal(["/resource"], [.. document.Paths.Keys]);
        Assert.Equal([HttpMethod.Post], document.Paths["/resource"].Operations.Keys);
        Assert.Single(document.Paths["/resource"].Operations);
    }

    [Theory]
    [InlineData("SomeParam", "someParam")]
    [InlineData("FooBar.SomeParam", "fooBar.someParam")]
    [InlineData("A.B", "a.b")]
    [InlineData("", "")]
    [InlineData(null, null)]
    public void GetSwagger_SupportsOption_DescribeAllParametersInCamelCase(
        string parameterName,
        string expectedOpenApiParameterName)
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
                            Name = parameterName,
                            Source = BindingSource.Path
                        }
                    ])
            ],
            options: new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo>
                {
                    ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" }
                },
                DescribeAllParametersInCamelCase = true
            }
        );

        var document = subject.GetSwagger("v1");

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        var parameter = Assert.Single(operation.Parameters);
        Assert.Equal(expectedOpenApiParameterName, parameter.Name);
    }

    [Theory]
    [InlineData("SomeParam", "someParam")]
    [InlineData("FooBar.SomeParam", "fooBar.someParam")]
    [InlineData("A.B", "a.b")]
    [InlineData("", "")]
    [InlineData(null, null)]
    public void GetSwagger_SupportsOption_DescribeAllParametersInCamelCase_ForParametersFromMetadata(
        string parameterName,
        string expectedOpenApiParameterName)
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
                            Name = parameterName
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
                            Name = parameterName,
                            Source = BindingSource.Path,
                            ModelMetadata = ModelMetadataFactory.CreateForType(typeof(string)),
                            Type = typeof(string)
                        }
                    ]),
            ],
            options: new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo>
                {
                    ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" }
                },
                DescribeAllParametersInCamelCase = true
            }
        );

        var document = subject.GetSwagger("v1");

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        var parameter = Assert.Single(operation.Parameters);
        Assert.Equal(expectedOpenApiParameterName, parameter.Name);
    }

    [Fact]
    public void GetSwagger_SupportsOption_Servers()
    {
        var subject = Subject(
            apiDescriptions: [],
            options: new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo>
                {
                    ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" }
                },
                Servers =
                [
                    new OpenApiServer { Url = "http://tempuri.org/api" }
                ]
            }
        );

        var document = subject.GetSwagger("v1");

        var server = Assert.Single(document.Servers);
        Assert.Equal("http://tempuri.org/api", server.Url);
    }

    [Fact]
    public void GetSwagger_SupportsOption_Servers_ForEveryDocument()
    {
        var subject = Subject(
            apiDescriptions: [],
            options: new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo>
                {
                    ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" },
                    ["v2"] = new OpenApiInfo { Version = "V2", Title = "Test API" }
                },
                Servers =
                [
                    new OpenApiServer { Url = "http://tempuri.org/api" }
                ]
            }
        );

        foreach (var documentName in new[] { "v1", "v2" })
        {
            var document = subject.GetSwagger(documentName);
            var server = Assert.Single(document.Servers);
            Assert.Equal("http://tempuri.org/api", server.Url);
        }
    }

    [Fact]
    public void GetSwagger_SupportsOption_SecuritySchemes()
    {
        var subject = Subject(
            apiDescriptions: [],
            options: new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo>
                {
                    ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" }
                },
                SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>
                {
                    ["basic"] = new OpenApiSecurityScheme { Type = SecuritySchemeType.Http, Scheme = "basic" }
                }
            }
        );

        var document = subject.GetSwagger("v1");

        Assert.Equal(["basic"], document.Components.SecuritySchemes.Keys);
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, new string[] { "Bearer" })]
    public async Task GetSwagger_SupportsOption_InferSecuritySchemes(
        bool inferSecuritySchemes,
        string[] expectedSecuritySchemeNames)

    {
        var subject = Subject(
            apiDescriptions: [],
            authenticationSchemes: [
                new AuthenticationScheme("Bearer", null, typeof(IAuthenticationHandler)),
                new AuthenticationScheme("Cookies", null, typeof(IAuthenticationHandler))
            ],
            options: new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo>
                {
                    ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" }
                },
                InferSecuritySchemes = inferSecuritySchemes
            }
        );

        var document = await subject.GetSwaggerAsync("v1");

        Assert.Equal(expectedSecuritySchemeNames, document.Components.SecuritySchemes?.Keys);
    }

    [Theory]
    [InlineData(false, null)]
    [InlineData(true, new string[] { "Bearer", "Cookies" })]
    public async Task GetSwagger_SupportsOption_SecuritySchemesSelector(
        bool inferSecuritySchemes,
        string[] expectedSecuritySchemeNames)

    {
        var subject = Subject(
            apiDescriptions: [],
            authenticationSchemes: [
                new AuthenticationScheme("Bearer", null, typeof(IAuthenticationHandler)),
                new AuthenticationScheme("Cookies", null, typeof(IAuthenticationHandler))
            ],
            options: new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo>
                {
                    ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" }
                },
                InferSecuritySchemes = inferSecuritySchemes,
                SecuritySchemesSelector = (authenticationSchemes) =>
                    authenticationSchemes
                        .ToDictionary(
                            (authScheme) => authScheme.Name,
                            (authScheme) => new OpenApiSecurityScheme() as IOpenApiSecurityScheme)
            }
        );

        var document = await subject.GetSwaggerAsync("v1");

        Assert.Equal(expectedSecuritySchemeNames, document.Components.SecuritySchemes?.Keys);
    }

    [Fact]
    public void GetSwagger_SupportsOption_ParameterFilters()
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
                        new ApiParameterDescription { Name = "param", Source = BindingSource.Query }
                    ])
            ],
            options: new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo>
                {
                    ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" }
                },
                ParameterFilters =
                [
                    new TestParameterFilter()
                ]
            }
        );

        var document = subject.GetSwagger("v1");

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        Assert.Equal(2, operation.Parameters[0].Extensions.Count);
        Assert.Equal("bar", ((JsonNodeExtension)operation.Parameters[0].Extensions["X-foo"]).Node.GetValue<string>());
        Assert.Equal("v1", ((JsonNodeExtension)operation.Parameters[0].Extensions["X-docName"]).Node.GetValue<string>());
    }

    [Fact]
    public void GetSwagger_SupportsOption_RequestBodyFilters()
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
                        new ApiParameterDescription { Name = "param", Source = BindingSource.Body }
                    ])
            ],
            options: new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo>
                {
                    ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" }
                },
                RequestBodyFilters =
                [
                    new TestRequestBodyFilter()
                ]
            }
        );

        var document = subject.GetSwagger("v1");

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        Assert.Equal(2, operation.RequestBody.Extensions.Count);

        Assert.Equal("bar", ((JsonNodeExtension)operation.RequestBody.Extensions["X-foo"]).Node.GetValue<string>());
        Assert.Equal("v1", ((JsonNodeExtension)operation.RequestBody.Extensions["X-docName"]).Node.GetValue<string>());
    }

    [Fact]
    public void GetSwagger_SupportsOption_OperationFilters()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithNoParameters), groupName: "v1", httpMethod: "POST", relativePath: "resource")
            ],
            options: new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo>
                {
                    ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" }
                },
                OperationFilters =
                [
                    new TestOperationFilter()
                ]
            }
        );

        var document = subject.GetSwagger("v1");

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        Assert.Equal(2, operation.Extensions.Count);

        Assert.Equal("bar", ((JsonNodeExtension)operation.Extensions["X-foo"]).Node.GetValue<string>());
        Assert.Equal("v1", ((JsonNodeExtension)operation.Extensions["X-docName"]).Node.GetValue<string>());
    }

    [Fact]
    public void GetSwagger_SupportsOption_DocumentFilters()
    {
        var subject = Subject(
            apiDescriptions: [],
            options: new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo>
                {
                    ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" }
                },
                DocumentFilters =
                [
                    new TestDocumentFilter()
                ]
            }
        );

        var document = subject.GetSwagger("v1");

        Assert.Equal(2, document.Extensions.Count);
        Assert.Contains("ComplexType", document.Components.Schemas.Keys);

        Assert.Equal("bar", ((JsonNodeExtension)document.Extensions["X-foo"]).Node.GetValue<string>());
        Assert.Equal("v1", ((JsonNodeExtension)document.Extensions["X-docName"]).Node.GetValue<string>());
    }

    [Fact]
    public void GetSwagger_DocumentFiltersChangingInfo_DoNotChangeTheConfiguredInfo()
    {
        var info = InfoWithContactAndExtension();
        var subject = Subject(
            apiDescriptions: [],
            options: new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo> { ["v1"] = info },
                DocumentFilters = [new InfoChangingDocumentFilter()]
            }
        );

        var first = subject.GetSwagger("v1");
        var second = subject.GetSwagger("v1");

        Assert.NotSame(first.Info, second.Info);
        Assert.Equal(("1", "c1"), (first.Info.Description, first.Info.Contact.Name));
        Assert.Equal(("1", "c1"), (second.Info.Description, second.Info.Contact.Name));
        Assert.False(second.Info.Extensions.ContainsKey("x-gen"));
        Assert.Null(info.Description);
        Assert.Equal("c", info.Contact.Name);
        Assert.True(info.Extensions.ContainsKey("x-gen"));
    }

    [Fact]
    public async Task GetSwaggerAsync_DocumentFiltersChangingInfo_DoNotChangeTheConfiguredInfo()
    {
        var info = InfoWithContactAndExtension();
        var subject = Subject(
            apiDescriptions: [],
            options: new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo> { ["v1"] = info },
                DocumentFilters = [new InfoChangingDocumentFilter()]
            }
        );

        var first = await subject.GetSwaggerAsync("v1");
        var second = await subject.GetSwaggerAsync("v1");

        Assert.NotSame(first.Info, second.Info);
        Assert.Equal(("1", "c1"), (second.Info.Description, second.Info.Contact.Name));
        Assert.Null(info.Description);
        Assert.Equal("c", info.Contact.Name);
        Assert.True(info.Extensions.ContainsKey("x-gen"));
    }

    [Fact]
    public async Task GetSwaggerAsync_SupportsOption_OperationFilters()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithNoParameters), groupName: "v1", httpMethod: "POST", relativePath: "resource")
            ],
            options: new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo>
                {
                    ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" }
                },
                OperationFilters =
                [
                    new TestOperationFilter()
                ]
            }
        );

        var document = await subject.GetSwaggerAsync("v1");

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        Assert.Equal(2, operation.Extensions.Count);

        Assert.Equal("bar", ((JsonNodeExtension)operation.Extensions["X-foo"]).Node.GetValue<string>());
        Assert.Equal("v1", ((JsonNodeExtension)operation.Extensions["X-docName"]).Node.GetValue<string>());
    }

    [Fact]
    public async Task GetSwaggerAsync_SupportsOption_OperationAsyncFilters()
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithNoParameters), groupName: "v1", httpMethod: "POST", relativePath: "resource")
            ],
            options: new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo>
                {
                    ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" }
                },
                OperationAsyncFilters =
                [
                    new TestOperationFilter()
                ]
            }
        );

        var document = await subject.GetSwaggerAsync("v1");

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        Assert.Equal(2, operation.Extensions.Count);

        Assert.Equal("bar", ((JsonNodeExtension)operation.Extensions["X-foo"]).Node.GetValue<string>());
        Assert.Equal("v1", ((JsonNodeExtension)operation.Extensions["X-docName"]).Node.GetValue<string>());
    }

    [Fact]
    public async Task GetSwaggerAsync_SupportsOption_DocumentAsyncFilters()
    {
        var subject = Subject(
            apiDescriptions: [],
            options: new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo>
                {
                    ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" }
                },
                DocumentAsyncFilters =
                [
                    new TestDocumentFilter()
                ]
            }
        );

        var document = await subject.GetSwaggerAsync("v1");

        Assert.Equal(2, document.Extensions.Count);
        Assert.Contains("ComplexType", document.Components.Schemas.Keys);

        Assert.Equal("bar", ((JsonNodeExtension)document.Extensions["X-foo"]).Node.GetValue<string>());
        Assert.Equal("v1", ((JsonNodeExtension)document.Extensions["X-docName"]).Node.GetValue<string>());
    }

    [Fact]
    public async Task GetSwaggerAsync_SupportsOption_DocumentFilters()
    {
        var subject = Subject(
            apiDescriptions: [],
            options: new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo>
                {
                    ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" }
                },
                DocumentFilters =
                [
                    new TestDocumentFilter()
                ]
            }
        );

        var document = await subject.GetSwaggerAsync("v1");

        Assert.Equal(2, document.Extensions.Count);
        Assert.Contains("ComplexType", document.Components.Schemas.Keys);

        Assert.Equal("bar", ((JsonNodeExtension)document.Extensions["X-foo"]).Node.GetValue<string>());
        Assert.Equal("v1", ((JsonNodeExtension)document.Extensions["X-docName"]).Node.GetValue<string>());
    }

    [Fact]
    public async Task GetSwaggerAsync_SupportsOption_RequestBodyAsyncFilters()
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
                        new ApiParameterDescription { Name = "param", Source = BindingSource.Body }
                    ])
            ],
            options: new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo>
                {
                    ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" }
                },
                RequestBodyAsyncFilters =
                [
                    new TestRequestBodyFilter()
                ]
            }
        );

        var document = await subject.GetSwaggerAsync("v1");

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        Assert.Equal(2, operation.RequestBody.Extensions.Count);

        Assert.Equal("bar", ((JsonNodeExtension)operation.RequestBody.Extensions["X-foo"]).Node.GetValue<string>());
        Assert.Equal("v1", ((JsonNodeExtension)operation.RequestBody.Extensions["X-docName"]).Node.GetValue<string>());
    }

    [Fact]
    public async Task GetSwaggerAsync_SupportsOption_RequestBodyFilters()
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
                        new ApiParameterDescription { Name = "param", Source = BindingSource.Body }
                    ])
            ],
            options: new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo>
                {
                    ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" }
                },
                RequestBodyFilters =
                [
                    new TestRequestBodyFilter()
                ]
            }
        );

        var document = await subject.GetSwaggerAsync("v1");

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        Assert.Equal(2, operation.RequestBody.Extensions.Count);

        Assert.Equal("bar", ((JsonNodeExtension)operation.RequestBody.Extensions["X-foo"]).Node.GetValue<string>());
        Assert.Equal("v1", ((JsonNodeExtension)operation.RequestBody.Extensions["X-docName"]).Node.GetValue<string>());
    }

    [Fact]
    public async Task GetSwaggerAsync_SupportsOption_ParameterFilters()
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
                        new ApiParameterDescription { Name = "param", Source = BindingSource.Query }
                    ])
            ],
            options: new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo>
                {
                    ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" }
                },
                ParameterFilters =
                [
                    new TestParameterFilter()
                ]
            }
        );

        var document = await subject.GetSwaggerAsync("v1");

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        Assert.Equal(2, operation.Parameters[0].Extensions.Count);

        Assert.Equal("bar", ((JsonNodeExtension)operation.Parameters[0].Extensions["X-foo"]).Node.GetValue<string>());
        Assert.Equal("v1", ((JsonNodeExtension)operation.Parameters[0].Extensions["X-docName"]).Node.GetValue<string>());
    }

    [Fact]
    public async Task GetSwaggerAsync_SupportsOption_ParameterAsyncFilters()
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
                        new ApiParameterDescription { Name = "param", Source = BindingSource.Query }
                    ])
            ],
            options: new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo>
                {
                    ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" }
                },
                ParameterAsyncFilters =
                [
                    new TestParameterFilter()
                ]
            }
        );

        var document = await subject.GetSwaggerAsync("v1");

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        Assert.Equal(2, operation.Parameters[0].Extensions.Count);

        Assert.Equal("bar", ((JsonNodeExtension)operation.Parameters[0].Extensions["X-foo"]).Node.GetValue<string>());
        Assert.Equal("v1", ((JsonNodeExtension)operation.Parameters[0].Extensions["X-docName"]).Node.GetValue<string>());
    }

    [Theory]
    [InlineData("query", "QUERY")]
    [InlineData("QUERY", "QUERY")]
    [InlineData("connect", "CONNECT")]
    [InlineData("CONNECT", "CONNECT")]
    [InlineData("purge", "PURGE")]
    [InlineData("FOO", "FOO")]
    public void GetSwagger_GeneratesSwaggerDocument_SupportsNonStandardHttpMethods(string httpMethod, string expected)
    {
        var subject = Subject(
            apiDescriptions:
            [
                ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionWithNoParameters), groupName: "v1", httpMethod: httpMethod, relativePath: "resource"),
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

        var operation = Assert.Single(document.Paths["/resource"].Operations);
        Assert.Equal(expected, operation.Key.Method);
        Assert.NotNull(operation.Value);
    }

    [Fact]
    public void GetSwagger_Throws_Exception_When_FromForm_Attribute_Used_With_IFormFile()
    {
        var parameterInfo = typeof(FakeController)
            .GetMethod(nameof(FakeController.ActionHavingIFormFileParamWithFromFormAttribute))
            .GetParameters()[0];

        var subject = Subject(
            apiDescriptions:
            [
               ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionHavingIFormFileParamWithFromFormAttribute),
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "resource",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "fileUpload", // Name of the parameter
                            Type = typeof(IFormFile), // Type of the parameter
                            ParameterDescriptor = new ControllerParameterDescriptor { ParameterInfo = parameterInfo }
                        }
                    ])
            ]
        );

        Assert.Throws<SwaggerGeneratorException>(() => subject.GetSwagger("v1"));
    }

    [Fact]
    public void GetSwagger_Works_As_Expected_When_FromForm_Attribute_Not_Used_With_IFormFile()
    {
        var paraminfo = typeof(FakeController)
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
                            ParameterDescriptor = new ControllerParameterDescriptor { ParameterInfo = paraminfo }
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
        Assert.Equal("V1", document.Info.Version);
        Assert.Equal("Test API", document.Info.Title);
        Assert.Equal(["/resource"], [.. document.Paths.Keys]);

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        Assert.NotNull(operation.Parameters);
        Assert.Equal(2, operation.Parameters.Count);
        Assert.Equal("param1", operation.Parameters[0].Name);
        Assert.Equal("param2", operation.Parameters[1].Name);
    }

    [Fact]
    public void GetSwagger_Works_As_Expected_When_FromForm_Attribute_With_SwaggerIgnore()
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

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        Assert.NotNull(operation.RequestBody);
        Assert.Equal(["multipart/form-data"], operation.RequestBody.Content.Keys);
        var mediaType = operation.RequestBody.Content["multipart/form-data"];
        Assert.NotNull(mediaType.Schema);
        Assert.Equal([nameof(SwaggerIngoreAnnotatedType.NotIgnoredString)], mediaType.Schema.Properties.Keys);
        Assert.NotNull(mediaType.Encoding);
        Assert.Equal([nameof(SwaggerIngoreAnnotatedType.NotIgnoredString)], mediaType.Encoding.Keys);
    }

    [Fact]
    public void GetSwagger_Works_As_Expected_When_FromFormObject()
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

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        Assert.NotNull(operation.RequestBody);
        Assert.Equal(["multipart/form-data"], operation.RequestBody.Content.Keys);
        var mediaType = operation.RequestBody.Content["multipart/form-data"];
        Assert.NotNull(mediaType.Schema);
        var reference = Assert.IsType<OpenApiSchemaReference>(mediaType.Schema);
        Assert.Equal(nameof(SwaggerIngoreAnnotatedType), reference.Reference.Id);
        Assert.NotNull(mediaType.Encoding);
        Assert.Equal([nameof(SwaggerIngoreAnnotatedType.NotIgnoredString)], mediaType.Encoding.Keys);
        Assert.Equal(ParameterStyle.Form, mediaType.Encoding[nameof(SwaggerIngoreAnnotatedType.NotIgnoredString)].Style);
    }

    [Fact]
    public void GetSwagger_Works_As_Expected_When_FromFormObject_AndString()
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

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        Assert.NotNull(operation.RequestBody);
        Assert.Equal(["multipart/form-data"], operation.RequestBody.Content.Keys);
        var mediaType = operation.RequestBody.Content["multipart/form-data"];
        Assert.NotNull(mediaType.Schema);
        Assert.NotEmpty(mediaType.Schema.AllOf);
        Assert.Equal(2, mediaType.Schema.AllOf.Count);
        var reference = Assert.IsType<OpenApiSchemaReference>(mediaType.Schema.AllOf[0]);
        Assert.Equal(nameof(SwaggerIngoreAnnotatedType), reference.Reference.Id);
        Assert.NotEmpty(mediaType.Schema.AllOf[1].Properties);
        Assert.Equal(["param2"], mediaType.Schema.AllOf[1].Properties.Keys);
        Assert.NotEmpty(mediaType.Encoding);
        Assert.Equal([nameof(SwaggerIngoreAnnotatedType.NotIgnoredString), "param2"], mediaType.Encoding.Keys);
    }

    [Fact]
    public void GetSwagger_GeneratesEncodingForArrayProperties_OfComplexTypeBoundFromForm()
    {
        var subject = Subject(
            apiDescriptions:
            [
               ApiDescriptionFactory.Create<FakeController>(
                    c => nameof(c.ActionHavingFromFormObjectWithArrayProperty),
                    groupName: "v1",
                    httpMethod: "POST",
                    relativePath: "resource",
                    parameterDescriptions:
                    [
                        new ApiParameterDescription
                        {
                            Name = "param1",
                            Source = BindingSource.Form,
                            Type = typeof(TypeWithArrayProperty),
                            ModelMetadata = ModelMetadataFactory.CreateForType(typeof(TypeWithArrayProperty))
                        }
                    ])
            ]
        );
        var document = subject.GetSwagger("v1");

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        Assert.NotNull(operation.RequestBody);
        Assert.Equal(["multipart/form-data"], operation.RequestBody.Content.Keys);
        var mediaType = operation.RequestBody.Content["multipart/form-data"];
        var reference = Assert.IsType<OpenApiSchemaReference>(mediaType.Schema);
        Assert.Equal(nameof(TypeWithArrayProperty), reference.Reference.Id);
        Assert.NotNull(mediaType.Encoding);
        Assert.Equal(
            [nameof(TypeWithArrayProperty.StringProperty), nameof(TypeWithArrayProperty.ArrayProperty)],
            mediaType.Encoding.Keys);
        Assert.Equal(ParameterStyle.Form, mediaType.Encoding[nameof(TypeWithArrayProperty.ArrayProperty)].Style);
    }

    [Fact]
    public void GetSwagger_PrefixesFormPropertiesOfComplexType_WithFromFormName()
    {
        var parameters = typeof(FakeController)
            .GetMethod(nameof(FakeController.ActionHavingNamedFromFormParameters))
            .GetParameters();

        var childItem = FromFormParameterDescriptor(parameters[1]);

        var subject = Subject(
            apiDescriptions:
            [
                FromFormApiDescription(
                    nameof(FakeController.ActionHavingNamedFromFormParameters),
                    FromFormParameter(parameters[0]),
                    FromFormProperty(childItem, nameof(FakeController.FormItem.Id)),
                    FromFormProperty(childItem, nameof(FakeController.FormItem.Name)))
            ]
        );

        var document = subject.GetSwagger("v1");

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        var mediaType = operation.RequestBody.Content["multipart/form-data"];
        Assert.Equal(["Id", "ChildItem.Id", "ChildItem.Name"], mediaType.Schema.Properties.Keys);
        Assert.Equal(["ChildItem.Name"], mediaType.Schema.Required);
        Assert.Equal(["Id", "ChildItem.Id", "ChildItem.Name"], mediaType.Encoding.Keys);
    }

    [Theory]
    [InlineData(false, "Child.Id", "Child.Name")]
    [InlineData(true, "child.id", "child.name")]
    public void GetSwagger_PrefixesFormPropertiesOfComplexType_WithFromFormName_WhenNamesDoNotClash(
        bool describeAllParametersInCamelCase,
        string expectedIdName,
        string expectedNameName)
    {
        var parameters = typeof(FakeController)
            .GetMethod(nameof(FakeController.ActionHavingNamedFromFormObject))
            .GetParameters();

        var child = FromFormParameterDescriptor(parameters[0]);

        var subject = Subject(
            apiDescriptions:
            [
                FromFormApiDescription(
                    nameof(FakeController.ActionHavingNamedFromFormObject),
                    FromFormProperty(child, nameof(FakeController.FormItem.Id)),
                    FromFormProperty(child, nameof(FakeController.FormItem.Name)))
            ],
            options: new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo>
                {
                    ["v1"] = new OpenApiInfo { Version = "V1", Title = "Test API" }
                },
                DescribeAllParametersInCamelCase = describeAllParametersInCamelCase
            }
        );

        var document = subject.GetSwagger("v1");

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        var mediaType = operation.RequestBody.Content["multipart/form-data"];
        Assert.Equal([expectedIdName, expectedNameName], mediaType.Schema.Properties.Keys);
        Assert.Equal([expectedNameName], mediaType.Schema.Required);
        Assert.Equal([expectedIdName, expectedNameName], mediaType.Encoding.Keys);
    }

    [Fact]
    public void GetSwagger_PrefixesFormPropertiesOfComplexType_WithBindPrefix()
    {
        var parameters = typeof(FakeController)
            .GetMethod(nameof(FakeController.ActionHavingFromFormObjectWithBindPrefix))
            .GetParameters();

        var item = FromFormParameterDescriptor(parameters[0]);

        var subject = Subject(
            apiDescriptions:
            [
                FromFormApiDescription(
                    nameof(FakeController.ActionHavingFromFormObjectWithBindPrefix),
                    FromFormProperty(item, nameof(FakeController.FormItem.Id)),
                    FromFormProperty(item, nameof(FakeController.FormItem.Name)))
            ]
        );

        var document = subject.GetSwagger("v1");

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        var mediaType = operation.RequestBody.Content["multipart/form-data"];
        Assert.Equal(["Pre.Id", "Pre.Name"], mediaType.Schema.Properties.Keys);
        Assert.Equal(["Pre.Id", "Pre.Name"], mediaType.Encoding.Keys);
    }

    [Fact]
    public void GetSwagger_PrefixesNestedFormPropertiesOfComplexType_WithFromFormName()
    {
        var parameters = typeof(FakeController)
            .GetMethod(nameof(FakeController.ActionHavingNamedFromFormObjectWithNestedObject))
            .GetParameters();

        var order = FromFormParameterDescriptor(parameters[0]);

        // ApiExplorer already includes the name of the nested property
        var subject = Subject(
            apiDescriptions:
            [
                FromFormApiDescription(
                    nameof(FakeController.ActionHavingNamedFromFormObjectWithNestedObject),
                    FromFormProperty(order, nameof(FakeController.FormOrder.Id), containerType: typeof(FakeController.FormOrder)),
                    FromFormProperty(order, nameof(FakeController.FormItem.Id), "Item.Id"),
                    FromFormProperty(order, nameof(FakeController.FormItem.Name), "Item.Name"))
            ]
        );

        var document = subject.GetSwagger("v1");

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        var mediaType = operation.RequestBody.Content["multipart/form-data"];
        Assert.Equal(["Order.Id", "Order.Item.Id", "Order.Item.Name"], mediaType.Schema.Properties.Keys);
        Assert.Equal(["Order.Item.Name"], mediaType.Schema.Required);
        Assert.Equal(["Order.Id", "Order.Item.Id", "Order.Item.Name"], mediaType.Encoding.Keys);
    }

    [Fact]
    public void GetSwagger_PrefixesFormFilePropertiesOfComplexType_WithFromFormName()
    {
        var parameters = typeof(FakeController)
            .GetMethod(nameof(FakeController.ActionHavingNamedFromFormObjectWithFormFile))
            .GetParameters();

        var upload = FromFormParameterDescriptor(parameters[0]);

        var subject = Subject(
            apiDescriptions:
            [
                FromFormApiDescription(
                    nameof(FakeController.ActionHavingNamedFromFormObjectWithFormFile),
                    FromFormProperty(upload, nameof(FakeController.FormUpload.Title), containerType: typeof(FakeController.FormUpload)),
                    FromFormProperty(upload, nameof(FakeController.FormUpload.File), containerType: typeof(FakeController.FormUpload), source: BindingSource.FormFile))
            ]
        );

        var document = subject.GetSwagger("v1");

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        var mediaType = operation.RequestBody.Content["multipart/form-data"];
        Assert.Equal(["Doc.Title", "Doc.File"], mediaType.Schema.Properties.Keys);
        Assert.Equal(JsonSchemaTypes.String, mediaType.Schema.Properties["Doc.File"].Type);
        Assert.Equal("binary", mediaType.Schema.Properties["Doc.File"].Format);
        Assert.Equal(["Doc.Title", "Doc.File"], mediaType.Encoding.Keys);
    }

    [Theory]
    [InlineData(nameof(FakeController.ActionHavingFromFormObjectWithoutName))]
    [InlineData(nameof(FakeController.ActionHavingFromFormObjectWithEmptyName))]
    public void GetSwagger_DoesNotPrefixFormPropertiesOfComplexType_WithoutFromFormName(string actionName)
    {
        // With an empty name, MVC binds the properties without a prefix too
        var parameters = typeof(FakeController)
            .GetMethod(actionName)
            .GetParameters();

        var item = FromFormParameterDescriptor(parameters[0]);

        var subject = Subject(
            apiDescriptions:
            [
                FromFormApiDescription(
                    actionName,
                    FromFormProperty(item, nameof(FakeController.FormItem.Id)),
                    FromFormProperty(item, nameof(FakeController.FormItem.Name)))
            ]
        );

        var document = subject.GetSwagger("v1");

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        var mediaType = operation.RequestBody.Content["multipart/form-data"];
        Assert.Equal(["Id", "Name"], mediaType.Schema.Properties.Keys);
        Assert.Equal(["Name"], mediaType.Schema.Required);
    }

    [Fact]
    public void GetSwagger_DoesNotPrefixFormPropertiesOfComplexType_BoundToControllerPropertyWithFromFormName()
    {
        // ApiExplorer already includes the name of a bound controller property in the names of its properties
        var property = typeof(FakeController).GetProperty(nameof(FakeController.BoundFormItem));

        var boundFormItem = new ControllerBoundPropertyDescriptor
        {
            Name = property.Name,
            ParameterType = property.PropertyType,
            PropertyInfo = property,
            BindingInfo = BindingInfo.GetBindingInfo(property.GetCustomAttributes()),
        };

        var subject = Subject(
            apiDescriptions:
            [
                FromFormApiDescription(
                    nameof(FakeController.ActionWithNoParameters),
                    FromFormProperty(boundFormItem, nameof(FakeController.FormItem.Id), "Bound.Id"),
                    FromFormProperty(boundFormItem, nameof(FakeController.FormItem.Name), "Bound.Name"))
            ]
        );

        var document = subject.GetSwagger("v1");

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        var mediaType = operation.RequestBody.Content["multipart/form-data"];
        Assert.Equal(["Bound.Id", "Bound.Name"], mediaType.Schema.Properties.Keys);
        Assert.Equal(["Bound.Id", "Bound.Name"], mediaType.Encoding.Keys);
    }

    [Fact]
    public void GetSwagger_DoesNotPrefixFormParameter_WithoutModelMetadata()
    {
        // Without metadata a property can't be told apart from the parameter itself, so the name is kept
        var parameters = typeof(FakeController)
            .GetMethod(nameof(FakeController.ActionHavingNamedFromFormObject))
            .GetParameters();

        var child = FromFormParameterDescriptor(parameters[0]);

        var subject = Subject(
            apiDescriptions:
            [
                FromFormApiDescription(
                    nameof(FakeController.ActionHavingNamedFromFormObject),
                    new ApiParameterDescription { Name = "Child", Source = BindingSource.Form, ParameterDescriptor = child })
            ]
        );

        var document = subject.GetSwagger("v1");

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        var mediaType = operation.RequestBody.Content["multipart/form-data"];
        Assert.Equal(["Child"], mediaType.Schema.Properties.Keys);
    }

    [Fact]
    public void GetSwagger_Works_As_Expected_When_TypeIsEnum_AndModelMetadataTypeIsString()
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

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        Assert.Equal("param1", operation.Parameters[0].Name);
        Assert.NotNull(operation.Parameters[0].Schema);
        var reference = Assert.IsType<OpenApiSchemaReference>(operation.Parameters[0].Schema);
        Assert.Equal(nameof(IntEnum), reference.Reference.Id);
    }

    [Fact]
    public void GetSwagger_Copies_Description_From_GeneratedSchema()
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

        var operation = document.Paths["/resource"].Operations[HttpMethod.Post];
        Assert.NotEmpty(operation.Parameters);
        Assert.Equal(nameof(TypeWithDefaultAttributeOnEnum.EnumWithDefault), operation.Parameters[0].Name);
        Assert.Equal(document.Components.Schemas[nameof(IntEnum)].Description, operation.Parameters[0].Description);
        Assert.Equal(nameof(TypeWithDefaultAttributeOnEnum.EnumArrayWithDefault), operation.Parameters[1].Name);
        Assert.Equal(document.Components.Schemas[nameof(IntEnum)].Description, operation.Parameters[1].Description);
    }

    [Fact]
    public void GetSwagger_GenerateConsumesSchemas_ForProvidedOpenApiOperationWithSeveralFromForms()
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

        Assert.Equal("OperationIdSetInMetadata", document.Paths["/resource"].Operations[HttpMethod.Post].OperationId);
        var content = Assert.Single(document.Paths["/resource"].Operations[HttpMethod.Post].RequestBody.Content);
        Assert.Equal("application/someMediaType", content.Key);
        Assert.NotNull(content.Value.Schema);
        Assert.NotNull(content.Value.Schema.AllOf);
        var reference = Assert.IsType<OpenApiSchemaReference>(content.Value.Schema.AllOf[0]);
        Assert.Equal("TestDto", reference.Reference.Id);
        reference = Assert.IsType<OpenApiSchemaReference>(content.Value.Schema.AllOf[1]);
        Assert.Equal("TypeWithDefaultAttributeOnEnum", reference.Reference.Id);
    }

    [Fact]
    public void GetSwagger_GenerateConsumesSchemas_ForProvidedOpenApiOperationWithIFormFile()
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

        Assert.Equal("OperationIdSetInMetadata", document.Paths["/resource"].Operations[HttpMethod.Post].OperationId);
        var content = Assert.Single(document.Paths["/resource"].Operations[HttpMethod.Post].RequestBody.Content);
        Assert.Equal("application/someMediaType", content.Key);
        Assert.NotNull(content.Value.Schema);
        Assert.Equal(JsonSchemaTypes.Object, content.Value.Schema.Type);
        Assert.NotEmpty(content.Value.Schema.Properties);
        Assert.NotNull(content.Value.Schema.Properties["param"]);
        Assert.Equal(JsonSchemaTypes.String, content.Value.Schema.Properties["param"].Type);
        Assert.Equal("binary", content.Value.Schema.Properties["param"].Format);
        Assert.NotNull(content.Value.Encoding);
        Assert.NotNull(content.Value.Encoding["param"]);
        Assert.Equal(ParameterStyle.Form, content.Value.Encoding["param"].Style);
    }

    [Fact]
    public void GetSwagger_GenerateConsumesSchemas_ForProvidedOpenApiOperationWithIFormFileCollection()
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

        Assert.Equal("OperationIdSetInMetadata", document.Paths["/resource"].Operations[HttpMethod.Post].OperationId);
        var content = Assert.Single(document.Paths["/resource"].Operations[HttpMethod.Post].RequestBody.Content);
        Assert.Equal("application/someMediaType", content.Key);
        Assert.NotNull(content.Value.Schema);
        Assert.Equal(JsonSchemaTypes.Object, content.Value.Schema.Type);
        Assert.NotEmpty(content.Value.Schema.Properties);
        Assert.NotNull(content.Value.Schema.Properties["param"]);
        Assert.Equal(JsonSchemaTypes.Array, content.Value.Schema.Properties["param"].Type);
        Assert.NotNull(content.Value.Schema.Properties["param"].Items);
        Assert.Equal(JsonSchemaTypes.String, content.Value.Schema.Properties["param"].Items.Type);
        Assert.Equal("binary", content.Value.Schema.Properties["param"].Items.Format);
        Assert.NotNull(content.Value.Encoding);
        Assert.NotNull(content.Value.Encoding["param"]);
        Assert.Equal(ParameterStyle.Form, content.Value.Encoding["param"].Style);
    }

    [Fact]
    public void GetSwagger_GenerateConsumesSchemas_ForProvidedOpenApiOperationWithStringFromForm()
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

        Assert.Equal("OperationIdSetInMetadata", document.Paths["/resource"].Operations[HttpMethod.Post].OperationId);
        var content = Assert.Single(document.Paths["/resource"].Operations[HttpMethod.Post].RequestBody.Content);
        Assert.Equal("application/someMediaType", content.Key);
        Assert.NotNull(content.Value.Schema);
        Assert.Equal(JsonSchemaTypes.Object, content.Value.Schema.Type);
        Assert.NotEmpty(content.Value.Schema.Properties);
        Assert.NotNull(content.Value.Schema.Properties["param"]);
        Assert.Equal(JsonSchemaTypes.String, content.Value.Schema.Properties["param"].Type);
        Assert.NotNull(content.Value.Encoding);
        Assert.NotNull(content.Value.Encoding["param"]);
        Assert.Equal(ParameterStyle.Form, content.Value.Encoding["param"].Style);
    }

    [Fact]
    public void GetSwagger_OpenApiOperationWithRawContent_IsHandled()
    {
        var methodInfo = typeof(FakeController).GetMethod(nameof(FakeController.ActionWithParameter));
        var actionDescriptor = new ActionDescriptor
        {
            EndpointMetadata =
            [
                new OpenApiOperation()
                {
                    RequestBody = new OpenApiRequestBody()
                    {
                        Content = new Dictionary<string, IOpenApiMediaType>
                        {
                            { "text/plain", new OpenApiMediaType() }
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
                ApiDescriptionFactory.Create(actionDescriptor, methodInfo, groupName: "v1", httpMethod: "POST", relativePath: "resource"),
            ]
        );

        var document = subject.GetSwagger("v1");

        Assert.Equal("V1", document.Info.Version);
        Assert.Equal("Test API", document.Info.Title);
        Assert.Equal(["/resource"], [.. document.Paths.Keys]);
        Assert.Equal([HttpMethod.Post], document.Paths["/resource"].Operations.Keys);
        Assert.Single(document.Paths["/resource"].Operations);
    }

    [Fact]
    public void GetSwagger_BindingSourceQueryParameter_NotThrowsException()
    {
        var apiDescription = new ApiDescription
        {
            HttpMethod = "GET",
            ActionDescriptor = new ActionDescriptor
            {
                RouteValues = new Dictionary<string, string>
                {
                    ["controller"] = "Catalog"
                }
            },
            RelativePath = "api/v1/Images/{image}",
            GroupName = "v1",
            ParameterDescriptions =
            {
                new ApiParameterDescription
                {
                    Name = "width",
                    Source = BindingSource.Query,
                    DefaultValue = string.Empty,
                    Type = typeof(int)
                }
            }
        };
        var subject = Subject(
            apiDescriptions:
            [
                apiDescription
            ],
            options: new SwaggerGeneratorOptions
            {
                SwaggerDocs = new Dictionary<string, OpenApiInfo>
                {
                    ["v1"] = new() { Version = "V1", Title = "Test API" }
                }
            }
        );

        var document = subject.GetSwagger("v1");

        Assert.NotNull(document);
    }

    private static OpenApiInfo InfoWithContactAndExtension() => new()
    {
        Version = "V1",
        Title = "Test API",
        Contact = new OpenApiContact { Name = "c" },
        Extensions = new Dictionary<string, IOpenApiExtension> { ["x-gen"] = new JsonNodeExtension("internal") },
    };

    /// <summary>Changes the document's Info the way a filter might: appends to it and removes an extension.</summary>
    private sealed class InfoChangingDocumentFilter : IDocumentFilter
    {
        public void Apply(OpenApiDocument swaggerDoc, DocumentFilterContext context)
        {
            swaggerDoc.Info.Description += "1";
            swaggerDoc.Info.Contact.Name += "1";
            swaggerDoc.Info.Extensions?.Remove("x-gen");
        }
    }

    private static ApiDescription FromFormApiDescription(string actionName, params ApiParameterDescription[] parameterDescriptions)
    {
        var apiDescription = ApiDescriptionFactory.Create<FakeController>(
            _ => actionName,
            groupName: "v1",
            httpMethod: "POST",
            relativePath: "resource");

        foreach (var parameterDescription in parameterDescriptions)
        {
            apiDescription.ParameterDescriptions.Add(parameterDescription);
        }

        return apiDescription;
    }

    private static ControllerParameterDescriptor FromFormParameterDescriptor(ParameterInfo parameter) => new()
    {
        Name = parameter.Name,
        ParameterType = parameter.ParameterType,
        ParameterInfo = parameter,
        BindingInfo = BindingInfo.GetBindingInfo(parameter.GetCustomAttributes()),
    };

    // These match the descriptions ApiExplorer creates for a [FromForm] action parameter of a simple type,
    // and for each property of one of a complex type, which has the action parameter as its descriptor.
    private static ApiParameterDescription FromFormParameter(ParameterInfo parameter)
    {
        var descriptor = FromFormParameterDescriptor(parameter);

        return new()
        {
            Name = descriptor.BindingInfo.BinderModelName ?? parameter.Name,
            Source = BindingSource.Form,
            Type = parameter.ParameterType,
            ModelMetadata = ModelMetadataFactory.CreateForParameter(parameter),
            ParameterDescriptor = descriptor,
        };
    }

    private static ApiParameterDescription FromFormProperty(
        ParameterDescriptor descriptor,
        string propertyName,
        string name = null,
        Type containerType = null,
        BindingSource source = null)
    {
        var modelMetadata = ModelMetadataFactory.CreateForProperty(containerType ?? typeof(FakeController.FormItem), propertyName);

        name ??= propertyName;

#if NET12_0_OR_GREATER
        // From ASP.NET Core 12, ApiExplorer adds the parameter's name itself (dotnet/aspnetcore#68344)
        if (descriptor is ControllerParameterDescriptor { BindingInfo.BinderModelName: { Length: > 0 } prefix })
        {
            name = $"{prefix}.{name}";
        }
#endif

        return new()
        {
            Name = name,
            Source = source ?? BindingSource.Form,
            Type = modelMetadata.ModelType,
            ModelMetadata = modelMetadata,
            ParameterDescriptor = descriptor,
        };
    }

    private static ApiDescription[] CreateConsumesDisambiguatedDescriptionsWithDistinctContracts()
    {
        return
        [
            ApiDescriptionFactory.Create<FakeController>(
                c => nameof(c.ActionConsumingForm),
                groupName: "v1",
                httpMethod: "POST",
                relativePath: "form",
                parameterDescriptions:
                [
                    new ApiParameterDescription
                    {
                        Name = "param",
                        Source = BindingSource.Form,
                    }
                ],
                supportedResponseTypes:
                [
                    new ApiResponseType
                    {
                        ApiResponseFormats = [new ApiResponseFormat { MediaType = "application/json" }],
                        StatusCode = 200,
                    }
                ]),

            ApiDescriptionFactory.Create<FakeController>(
                c => nameof(c.ActionConsumingJsonBody),
                groupName: "v1",
                httpMethod: "POST",
                relativePath: "form",
                parameterDescriptions:
                [
                    new ApiParameterDescription
                    {
                        Name = "param",
                        Source = BindingSource.Body,
                    },
                    new ApiParameterDescription
                    {
                        Name = "extra",
                        Source = BindingSource.Query,
                    }
                ],
                supportedResponseTypes:
                [
                    new ApiResponseType
                    {
                        ApiResponseFormats = [new ApiResponseFormat { MediaType = "application/json" }],
                        StatusCode = 201,
                    }
                ]),
        ];
    }

    private static void AssertMergedConsumesOperationContracts(OpenApiOperation operation)
    {
        Assert.NotNull(operation.RequestBody);
        Assert.Equal(
            ["application/x-www-form-urlencoded", "multipart/form-data", "application/json"],
            operation.RequestBody.Content.Keys);
        var extraParameter = Assert.Single(operation.Parameters, (parameter) => parameter.Name == "extra");
        Assert.Equal(ParameterLocation.Query, extraParameter.In);
        Assert.Contains("200", operation.Responses.Keys);
        Assert.Contains("201", operation.Responses.Keys);
    }

    private static SwaggerGenerator Subject(
        IEnumerable<ApiDescription> apiDescriptions,
        SwaggerGeneratorOptions options = null,
        IEnumerable<AuthenticationScheme> authenticationSchemes = null,
        List<ISchemaFilter> schemaFilters = null,
        IDictionary<Type, Func<IOpenApiSchema>> customTypeMappings = null)
    {
        var schemaGeneratorOptions = new SchemaGeneratorOptions
        {
            CustomTypeMappings = customTypeMappings ?? new Dictionary<Type, Func<IOpenApiSchema>>(),
            SchemaFilters = schemaFilters ?? [],
        };

        return new SwaggerGenerator(
            options ?? DefaultOptions,
            new FakeApiDescriptionGroupCollectionProvider(apiDescriptions),
            new SchemaGenerator(schemaGeneratorOptions, new JsonSerializerDataContractResolver(new JsonSerializerOptions())),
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
}
