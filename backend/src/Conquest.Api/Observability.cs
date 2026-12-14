using OpenTelemetry.Exporter;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;

namespace Conquest.Api;

public static class Observability
{
    /// <summary>Logs go to the console and, when <c>Seq:Url</c> is set, to Seq together with traces and metrics.</summary>
    public static WebApplicationBuilder AddObservability(this WebApplicationBuilder builder)
    {
        var seqUrl = builder.Configuration["Seq:Url"]?.TrimEnd('/');

        builder.Services.AddSerilog((_, logger) =>
        {
            logger.ReadFrom.Configuration(builder.Configuration)
                .Enrich.FromLogContext()
                .Enrich.WithProperty("Application", "Conquest.Api")
                .WriteTo.Console();

            if (!string.IsNullOrEmpty(seqUrl))
            {
                logger.WriteTo.Seq(seqUrl);
            }
        });

        var telemetry = builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService("Conquest.Api"))
            .WithTracing(tracing => tracing
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddSource("Npgsql"))
            .WithMetrics(metrics => metrics
                .AddAspNetCoreInstrumentation()
                .AddRuntimeInstrumentation()
                .AddMeter("Npgsql"));

        if (!string.IsNullOrEmpty(seqUrl))
        {
            telemetry
                .WithTracing(tracing => tracing.AddOtlpExporter(options => Configure(options, $"{seqUrl}/ingest/otlp/v1/traces")))
                .WithMetrics(metrics => metrics.AddOtlpExporter(options => Configure(options, $"{seqUrl}/ingest/otlp/v1/metrics")));
        }

        return builder;
    }

    private static void Configure(OtlpExporterOptions options, string endpoint)
    {
        options.Endpoint = new Uri(endpoint);
        options.Protocol = OtlpExportProtocol.HttpProtobuf;
    }
}
