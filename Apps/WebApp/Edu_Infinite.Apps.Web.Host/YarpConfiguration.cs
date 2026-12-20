// Copyright (c) Duende Software. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Duende.Bff;
using Duende.Bff.Yarp;
using Yarp.ReverseProxy.Configuration;

public static class YarpConfigurator
{
   public static void Configure(this IReverseProxyBuilder builder)
   {
      builder.LoadFromMemory(
      [
          new RouteConfig
          {
             RouteId = "checkout",
             ClusterId = "cluster1",
             Order = -1,
             AuthorizationPolicy = "default",
             Match = new RouteMatch { Path = "/api/checkout/orders/{**orderPath}" }
          }.WithAccessToken(TokenType.User).WithAntiforgeryCheck(),
          new RouteConfig()
            {
                RouteId = "api",
                ClusterId = "cluster1",

                Match = new RouteMatch
                {
                    Path = "/api/{**catch-all}"
                }
            }.WithOptionalUserAccessToken(),
                ],
              [
          new ClusterConfig
            {
                ClusterId = "cluster1",

                Destinations = new Dictionary<string, DestinationConfig>(StringComparer.OrdinalIgnoreCase)
                {
                    { "destination1", new DestinationConfig() { Address = "https://localhost:44341" } },
                }
            }
      ]);
   }
}