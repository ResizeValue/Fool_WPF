using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Fool_WPF.Net
{
    /// <summary>How hosting a lobby ended up being reachable from outside the LAN.</summary>
    enum Reach
    {
        Checking,
        Mapped,        // the router opened the port for us
        AlreadyOpen,   // no NAT in the way, or the port was already forwarded
        Manual         // no UPnP - the player has to forward the port themselves
    }

    /// <summary>
    /// Asks the router to forward the game port, so a lobby can be joined from the internet
    /// rather than only across the LAN.
    ///
    /// This is a deliberately small UPnP IGD client - SSDP to find the gateway, then two SOAP
    /// calls - written out rather than pulled in as a package, since the project otherwise has
    /// no dependencies. If anything fails we fall back to telling the player what to forward by
    /// hand, which is the same thing they would have had to do anyway.
    /// </summary>
    class Port_Mapper : IDisposable
    {
        const string WanIp = "urn:schemas-upnp-org:service:WANIPConnection:1";
        const string WanPpp = "urn:schemas-upnp-org:service:WANPPPConnection:1";

        readonly int port;
        readonly string localAddress;
        string controlUrl;
        string serviceType;
        bool mapped;

        public Reach Status { get; private set; } = Reach.Checking;
        public string PublicAddress { get; private set; }
        public string LocalAddress => localAddress;
        public int Port => port;

        public Port_Mapper(int port, string localAddress)
        {
            this.port = port;
            this.localAddress = localAddress;
        }

        /// <summary>Find the gateway, open the port, and work out the public address.</summary>
        public async Task Open()
        {
            try
            {
                if (await Find_Gateway())
                {
                    PublicAddress = await Get_External_Ip();
                    mapped = await Add_Mapping();
                    Status = mapped ? Reach.Mapped : Reach.Manual;
                }
                else
                {
                    Status = Reach.Manual;
                }
            }
            catch (Exception) { Status = Reach.Manual; }

            // Either there was no UPnP, or the router did not report an address. Fall back to
            // an external lookup so the player still has something to hand out.
            if (String.IsNullOrEmpty(PublicAddress))
                PublicAddress = await Lookup_Public_Ip();

            // No NAT at all - the machine already holds the public address.
            if (!mapped && PublicAddress == localAddress && !String.IsNullOrEmpty(PublicAddress))
                Status = Reach.AlreadyOpen;
        }

        // ---------- SSDP ----------

        async Task<bool> Find_Gateway()
        {
            string probe =
                "M-SEARCH * HTTP/1.1\r\n" +
                "HOST: 239.255.255.250:1900\r\n" +
                "MAN: \"ssdp:discover\"\r\n" +
                "MX: 2\r\n" +
                "ST: urn:schemas-upnp-org:device:InternetGatewayDevice:1\r\n\r\n";

            using UdpClient udp = new UdpClient();
            udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            byte[] bytes = Encoding.ASCII.GetBytes(probe);
            await udp.SendAsync(bytes, bytes.Length,
                new IPEndPoint(IPAddress.Parse("239.255.255.250"), 1900));

            using CancellationTokenSource stop = new CancellationTokenSource(2500);
            while (!stop.IsCancellationRequested)
            {
                UdpReceiveResult res;
                try { res = await udp.ReceiveAsync(stop.Token); }
                catch (Exception) { return false; }

                string reply = Encoding.ASCII.GetString(res.Buffer);
                Match m = Regex.Match(reply, @"LOCATION:\s*(\S+)", RegexOptions.IgnoreCase);
                if (!m.Success) continue;

                if (await Read_Device(m.Groups[1].Value)) return true;
            }
            return false;
        }

        /// <summary>Pull the WAN service's control URL out of the gateway's description.</summary>
        async Task<bool> Read_Device(string descriptionUrl)
        {
            try
            {
                using HttpClient http = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };
                string xml = await http.GetStringAsync(descriptionUrl);

                foreach (string type in new[] { WanIp, WanPpp })
                {
                    int at = xml.IndexOf(type, StringComparison.OrdinalIgnoreCase);
                    if (at < 0) continue;

                    Match m = Regex.Match(xml.Substring(at), @"<controlURL>\s*(.*?)\s*</controlURL>",
                                          RegexOptions.IgnoreCase | RegexOptions.Singleline);
                    if (!m.Success) continue;

                    Uri baseUri = new Uri(descriptionUrl);
                    controlUrl = new Uri(baseUri, m.Groups[1].Value).ToString();
                    serviceType = type;
                    return true;
                }
            }
            catch (Exception) { }
            return false;
        }

        // ---------- SOAP ----------

        async Task<string> Soap(string action, string body)
        {
            string envelope =
                "<?xml version=\"1.0\"?>" +
                "<s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" " +
                "s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\"><s:Body>" +
                "<u:" + action + " xmlns:u=\"" + serviceType + "\">" + body +
                "</u:" + action + "></s:Body></s:Envelope>";

            using HttpClient http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            using StringContent content = new StringContent(envelope, Encoding.UTF8, "text/xml");
            content.Headers.Add("SOAPAction", "\"" + serviceType + "#" + action + "\"");

            HttpResponseMessage res = await http.PostAsync(controlUrl, content);
            return res.IsSuccessStatusCode ? await res.Content.ReadAsStringAsync() : null;
        }

        async Task<string> Get_External_Ip()
        {
            try
            {
                string xml = await Soap("GetExternalIPAddress", "");
                if (xml == null) return null;
                Match m = Regex.Match(xml, @"<NewExternalIPAddress>\s*(.*?)\s*</NewExternalIPAddress>",
                                      RegexOptions.IgnoreCase);
                string ip = m.Success ? m.Groups[1].Value : null;
                return String.IsNullOrWhiteSpace(ip) || ip == "0.0.0.0" ? null : ip;
            }
            catch (Exception) { return null; }
        }

        async Task<bool> Add_Mapping()
        {
            try
            {
                string body =
                    "<NewRemoteHost></NewRemoteHost>" +
                    "<NewExternalPort>" + port + "</NewExternalPort>" +
                    "<NewProtocol>TCP</NewProtocol>" +
                    "<NewInternalPort>" + port + "</NewInternalPort>" +
                    "<NewInternalClient>" + localAddress + "</NewInternalClient>" +
                    "<NewEnabled>1</NewEnabled>" +
                    "<NewPortMappingDescription>Fool card game</NewPortMappingDescription>" +
                    "<NewLeaseDuration>0</NewLeaseDuration>";
                return await Soap("AddPortMapping", body) != null;
            }
            catch (Exception) { return false; }
        }

        /// <summary>
        /// Last resort when the router will not tell us. This does reveal the host's IP to a
        /// third party, which is unavoidable for "what is my public address" without UPnP.
        /// </summary>
        static async Task<string> Lookup_Public_Ip()
        {
            foreach (string url in new[] { "https://api.ipify.org", "https://ifconfig.me/ip" })
            {
                try
                {
                    using HttpClient http = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };
                    string ip = (await http.GetStringAsync(url)).Trim();
                    if (IPAddress.TryParse(ip, out _)) return ip;
                }
                catch (Exception) { }
            }
            return null;
        }

        /// <summary>Take the mapping back down so we do not leave a hole open on the router.</summary>
        public void Dispose()
        {
            if (!mapped || controlUrl == null) return;
            mapped = false;
            try
            {
                string body =
                    "<NewRemoteHost></NewRemoteHost>" +
                    "<NewExternalPort>" + port + "</NewExternalPort>" +
                    "<NewProtocol>TCP</NewProtocol>";
                Soap("DeletePortMapping", body).Wait(2500);
            }
            catch (Exception) { }
        }
    }
}
