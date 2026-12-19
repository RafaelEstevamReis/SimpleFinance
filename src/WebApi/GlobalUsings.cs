// Every using of this project, declared once. ImplicitUsings stays disabled, as in the library:
// what the compiler sees is written here, nothing arrives from the SDK's defaults, and no file
// carries a using of its own

global using Microsoft.AspNetCore.Authentication;
global using Microsoft.AspNetCore.Authorization;
global using Microsoft.AspNetCore.Builder;
global using Microsoft.AspNetCore.Http;
global using Microsoft.AspNetCore.Mvc;
global using Microsoft.AspNetCore.Mvc.Filters;
global using Microsoft.AspNetCore.Routing;
global using Microsoft.Extensions.Caching.Memory;
global using Microsoft.Extensions.DependencyInjection;
global using Microsoft.Extensions.Logging;
global using Microsoft.Extensions.Options;
global using Microsoft.OpenApi.Models;

global using ModelContextProtocol;
global using ModelContextProtocol.AspNetCore;
global using ModelContextProtocol.Protocol;
global using ModelContextProtocol.Server;

global using Serilog;
global using Serilog.Events;

global using Simple.DatabaseWrapper.Attributes;
global using Simple.Finance.Importers;
global using Simple.Finance.Importers.MT940;
global using Simple.Finance.Importers.OFX;
global using Simple.Sqlite;

global using Simple.Finance.WebApi;
global using Simple.Finance.WebApi.AccountManagement;
global using Simple.Finance.WebApi.AccountManagement.Tables;
global using Simple.Finance.WebApi.Auth;
global using Simple.Finance.WebApi.DataConverters;
global using Simple.Finance.WebApi.DTOs;
global using Simple.Finance.WebApi.Filters;
global using Simple.Finance.WebApi.Importing;
global using Simple.Finance.WebApi.Mcp;
global using Simple.Finance.WebApi.Mcp.DTOs;
global using Simple.Finance.WebApi.Mcp.Tools;

global using System;
global using System.Collections.Concurrent;
global using System.Collections.Generic;
global using System.ComponentModel;
global using System.Globalization;
global using System.IO;
global using System.Linq;
global using System.Reflection;
global using System.Security.Claims;
global using System.Text;
global using System.Text.Encodings.Web;
global using System.Text.Unicode;
global using System.Text.Json;
global using System.Text.Json.Serialization;
global using System.Threading;
global using System.Threading.Tasks;
