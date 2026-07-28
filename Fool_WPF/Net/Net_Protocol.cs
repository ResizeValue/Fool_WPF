using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Fool_WPF.Net
{
    /// <summary>
    /// Wire format: a 4-byte big-endian length followed by UTF-8 JSON. Small and inspectable,
    /// which matters more than compactness for a card game - a whole snapshot is well under a
    /// kilobyte.
    /// </summary>
    static class Net_Protocol
    {
        public const int GamePort = 24700;
        public const int DiscoveryPort = 24701;
        public const string DiscoveryPing = "FOOL_LOBBY_DISCOVER_V1";

        static readonly JsonSerializerOptions Json = new JsonSerializerOptions
        {
            IncludeFields = true,
            PropertyNamingPolicy = null
        };

        public static byte[] Encode(Net_Message m)
        {
            byte[] body = JsonSerializer.SerializeToUtf8Bytes(m, Json);
            byte[] frame = new byte[4 + body.Length];
            frame[0] = (byte)(body.Length >> 24);
            frame[1] = (byte)(body.Length >> 16);
            frame[2] = (byte)(body.Length >> 8);
            frame[3] = (byte)body.Length;
            Buffer.BlockCopy(body, 0, frame, 4, body.Length);
            return frame;
        }

        public static Net_Message Decode(byte[] body)
        {
            return JsonSerializer.Deserialize<Net_Message>(body, Json);
        }

        /// <summary>Read exactly one framed message, or null if the peer went away.</summary>
        public static async Task<Net_Message> ReadAsync(NetworkStream s, CancellationToken ct)
        {
            byte[] head = await ReadExact(s, 4, ct);
            if (head == null) return null;

            int len = (head[0] << 24) | (head[1] << 16) | (head[2] << 8) | head[3];
            if (len <= 0 || len > 4 * 1024 * 1024) return null;   // refuse absurd frames

            byte[] body = await ReadExact(s, len, ct);
            if (body == null) return null;

            try { return Decode(body); }
            catch (JsonException) { return null; }
        }

        static async Task<byte[]> ReadExact(NetworkStream s, int count, CancellationToken ct)
        {
            byte[] buf = new byte[count];
            int got = 0;
            while (got < count)
            {
                int n;
                try { n = await s.ReadAsync(buf.AsMemory(got, count - got), ct); }
                catch (IOException) { return null; }
                catch (ObjectDisposedException) { return null; }
                catch (OperationCanceledException) { return null; }
                if (n <= 0) return null;
                got += n;
            }
            return buf;
        }
    }

    enum Net_Kind
    {
        Hello = 0,       // client -> host: my name
        Lobby = 1,       // host -> client: who is in, and the settings
        Start = 2,       // host -> client: dealing now
        State = 3,       // host -> client: personalised snapshot
        Input = 4,       // client -> host: an intent
        Closed = 5,      // host -> client: lobby is gone
        Chat = 6         // either way
    }

    enum Net_Act
    {
        Attack = 0,      // play Cards from my hand as an attack
        Beat = 1,        // answer table attack AttackIndex with Cards[0]
        Take = 2,        // pick the table up
        Done = 3         // finished attacking
    }

    /// <summary>One envelope for everything; unused fields stay null.</summary>
    class Net_Message
    {
        public Net_Kind Kind;

        public string Name;              // Hello / Chat
        public string Text;              // Chat, Closed reason

        public Lobby_Dto Lobby;          // Lobby
        public Snapshot_Dto State;       // State

        public Net_Act Act;              // Input
        public int AttackIndex = -1;     // Input: which table attack is being answered
        public int[] Cards;              // Input: rank*8+suit of cards in my own hand
    }

    class Lobby_Dto
    {
        public string HostName;
        public string[] Players;         // seat order, seat 0 is the host
        public bool[] IsBot;
        public int DeckSize;
        public int PlayerCount;
        public int Difficulty;           // used for whatever seats end up as bots
        public int YourSeat = -1;
    }

    class Card_Dto
    {
        public int R;                    // rank index
        public int S;                    // suit index

        public Card_Dto() { }
        public Card_Dto(int r, int s) { R = r; S = s; }
    }

    class Seat_Dto
    {
        public string Name;
        public int Count;                // how many cards they hold
        public bool Finished;
        public bool IsBot;
        public Card_Dto[] Hand;          // filled in only for the recipient
    }

    class Attack_Dto
    {
        public Card_Dto Card;
        public Card_Dto Answer;
    }

    /// <summary>
    /// The whole visible game, rebuilt per recipient so nobody is sent another player's hand.
    /// </summary>
    class Snapshot_Dto
    {
        public Seat_Dto[] Seats;
        public Attack_Dto[] Table;
        public Card_Dto Trump;
        public int TrumpSuit;
        public int DeckLeft;
        public int DiscardCount;
        public bool TrumpVisible;
        public int Attacker;
        public int Defender;
        public int YourSeat;
        public string Prompt;
        public bool YourMove;
        public int Phase;                // the host's real phase; clients must not infer it
        public int DeckSize;
        public bool Over;
        public int Result;               // 1 win, 2 loss, 3 draw - from the recipient's view
        public int Score;
    }
}
