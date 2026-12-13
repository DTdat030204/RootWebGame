// Kênh đồng bộ phòng chơi P2P không cần backend server & không dùng database:
// - BroadcastChannel: đồng bộ tức thì 0ms giữa nhiều tab trình duyệt trên cùng máy.
// - PeerJS (WebRTC DataChannel): đồng bộ trực tiếp giữa nhiều máy / điện thoại khác mạng qua mã phòng #CODE.

const PEER_PREFIX = "root-woodland-v1-";
const PEER_CDN = "https://esm.sh/peerjs@1.5.4";
const ICE_SERVERS = [
    { urls: "stun:stun.l.google.com:19302" },
    { urls: "stun:stun1.l.google.com:19302" }
];

let PeerCtor = null;
let hashWatcherBound = false;
let hashCallbackRef = null;
let suppressNextHashEvent = false;

const state = {
    roomCode: null,
    playerId: null,
    isHost: false,
    dotnetRef: null,
    bc: null,
    peer: null,
    PeerCtor: null,
    hostPeerId: null,
    hostConn: null,
    guestConns: new Set(),
    pendingToHost: [],
    joinRetryTimer: null,
    reconnectTimer: null,
    isConnectingGuest: false,
    receivedFromHost: false,
    msgSeq: 0,
    seenIds: new Set(),
    localPeers: new Set()
};

function randomHex(len) {
    const arr = new Uint8Array(Math.ceil(len / 2));
    crypto.getRandomValues(arr);
    return Array.from(arr, b => b.toString(16).padStart(2, "0")).join("").slice(0, len);
}

function normalizeCode(raw) {
    if (!raw) return null;
    const cleaned = String(raw).trim().replace(/^[#?/]+/, "").replace(/[^a-zA-Z0-9]/g, "").toUpperCase();
    return cleaned.length >= 3 && cleaned.length <= 12 ? cleaned : null;
}

export function getOrCreateSessionIdentity() {
    let playerId = sessionStorage.getItem("root_player_id");
    if (!playerId) {
        playerId = "p-" + randomHex(8);
        sessionStorage.setItem("root_player_id", playerId);
    }
    let displayName = sessionStorage.getItem("root_player_name");
    if (!displayName) {
        displayName = "Người chơi " + playerId.slice(-3).toUpperCase();
        sessionStorage.setItem("root_player_name", displayName);
    }
    return { playerId, displayName };
}

export function setSessionDisplayName(name) {
    if (name && name.trim()) {
        sessionStorage.setItem("root_player_name", name.trim());
    }
}

export function getUrlRoomCode() {
    const fromHash = normalizeCode(window.location.hash);
    if (fromHash) return fromHash;
    const params = new URLSearchParams(window.location.search);
    return normalizeCode(params.get("room"));
}

export function setUrlRoomCode(code) {
    const norm = normalizeCode(code);
    const current = getUrlRoomCode();
    if (norm === current) return;

    suppressNextHashEvent = true;
    const base = window.location.pathname + window.location.search;
    if (norm) {
        history.replaceState(null, "", `${base}#${norm}`);
    } else {
        history.replaceState(null, "", base);
    }
    setTimeout(() => { suppressNextHashEvent = false; }, 50);
}

export function registerHashWatcher(dotnetRef) {
    hashCallbackRef = dotnetRef;
    if (hashWatcherBound) return;
    hashWatcherBound = true;

    window.addEventListener("hashchange", () => {
        if (suppressNextHashEvent || !hashCallbackRef) return;
        const code = getUrlRoomCode() || "";
        hashCallbackRef.invokeMethodAsync("OnUrlRoomCodeChanged", code).catch(() => {});
    });
}

export async function copyRoomLink(code) {
    const norm = normalizeCode(code) || state.roomCode || "";
    const url = `${window.location.origin}${window.location.pathname}${window.location.search}#${norm}`;
    try {
        await navigator.clipboard.writeText(url);
    } catch {
        const ta = document.createElement("textarea");
        ta.value = url;
        document.body.appendChild(ta);
        ta.select();
        document.execCommand("copy");
        document.body.removeChild(ta);
    }
    return url;
}

async function loadPeerJs() {
    if (PeerCtor) return PeerCtor;
    try {
        const mod = await Promise.race([
            import(PEER_CDN),
            new Promise((_, reject) => setTimeout(() => reject(new Error("peerjs-timeout")), 8000))
        ]);
        PeerCtor = mod.Peer || mod.default;
        return PeerCtor;
    } catch {
        return null;
    }
}

function makeEnvelope(route, payload, target = null) {
    return {
        _rootWire: 1,
        msgId: `${state.playerId}:${Date.now()}:${++state.msgSeq}`,
        route,
        from: state.playerId,
        target,
        payload
    };
}

function rememberId(id) {
    if (!id) return true;
    if (state.seenIds.has(id)) return false;
    state.seenIds.add(id);
    if (state.seenIds.size > 320) {
        const first = state.seenIds.values().next().value;
        state.seenIds.delete(first);
    }
    return true;
}

function notifyPeerCount() {
    if (!state.dotnetRef) return;
    const totalOthers = state.guestConns.size + state.localPeers.size + (state.hostConn && state.hostConn.open ? 1 : 0);
    state.dotnetRef.invokeMethodAsync("OnPeerCountChanged", totalOthers + 1).catch(() => {});
}

function handleIncomingEnvelope(env, sourceConn = null) {
    if (!env || env._rootWire !== 1 || !env.payload) return;
    if (env.from === state.playerId) return;

    if (state.isHost && sourceConn && env.from) {
        sourceConn._playerId = env.from;
        state.guestConns.add(sourceConn);
    }

    if (env.route === "to-host" && !state.isHost) return;
    if (env.route === "broadcast" && state.isHost) return;
    if (env.route === "to-player" && env.target !== state.playerId) return;

    if (!rememberId(env.msgId)) return;

    if (!state.isHost) {
        state.receivedFromHost = true;
        if (state.joinRetryTimer) {
            clearInterval(state.joinRetryTimer);
            state.joinRetryTimer = null;
        }
    }

    if (state.dotnetRef) {
        state.dotnetRef.invokeMethodAsync("OnWireMessageJson", env.payload).catch(() => {});
    }
}

function probeLocalBroadcastHost(bc, playerId) {
    return new Promise(resolve => {
        let settled = false;
        const onMsg = ev => {
            const d = ev.data;
            if (d && d._ctrl === "i-am-host" && d.hostId && d.hostId !== playerId) {
                settled = true;
                bc.removeEventListener("message", onMsg);
                resolve(true);
            }
        };
        bc.addEventListener("message", onMsg);
        bc.postMessage({ _ctrl: "who-is-host", sender: playerId });
        setTimeout(() => {
            if (!settled) {
                bc.removeEventListener("message", onMsg);
                resolve(false);
            }
        }, 90);
    });
}

function bindBroadcastChannel(bc) {
    bc.onmessage = ev => {
        const d = ev.data;
        if (!d) return;
        if (d._ctrl === "who-is-host" && state.isHost && d.sender !== state.playerId) {
            state.localPeers.add(d.sender);
            bc.postMessage({ _ctrl: "i-am-host", hostId: state.playerId });
            notifyPeerCount();
            return;
        }
        if (d._ctrl === "peer-hello" && d.sender && d.sender !== state.playerId) {
            state.localPeers.add(d.sender);
            notifyPeerCount();
            return;
        }
        if (d._rootWire === 1) {
            if (d.from) state.localPeers.add(d.from);
            handleIncomingEnvelope(d);
        }
    };
}

function attachGuestConnection(guestPeer, hostPeerId, onConnected) {
    if (!guestPeer || guestPeer.destroyed || state.isHost) return;
    if (state.hostConn && state.hostConn.open) return;

    const conn = guestPeer.connect(hostPeerId, {
        reliable: true,
        metadata: { playerId: state.playerId }
    });
    state.hostConn = conn;

    conn.on("open", () => {
        while (state.pendingToHost.length > 0) {
            try { conn.send(state.pendingToHost.shift()); } catch {}
        }
        notifyPeerCount();
        if (state.dotnetRef) {
            state.dotnetRef.invokeMethodAsync("OnTransportReconnected").catch(() => {});
        }
        if (onConnected) onConnected();
    });

    conn.on("data", data => handleIncomingEnvelope(data, conn));
    conn.on("close", () => {
        if (state.hostConn === conn) state.hostConn = null;
        notifyPeerCount();
        scheduleGuestReconnect();
    });
    conn.on("error", () => {
        if (state.hostConn === conn) state.hostConn = null;
        notifyPeerCount();
        scheduleGuestReconnect();
        if (onConnected) onConnected();
    });
}

function scheduleGuestReconnect() {
    if (state.isHost || !state.roomCode || state.reconnectTimer) return;
    if (state.localPeers.size > 0) return; // Đã có kết nối nội bộ qua BroadcastChannel cùng trình duyệt
    state.reconnectTimer = setTimeout(async () => {
        state.reconnectTimer = null;
        if (state.isHost || !state.roomCode) return;
        if (state.hostConn && state.hostConn.open) return;

        const Peer = state.PeerCtor || await loadPeerJs();
        if (!Peer || state.isHost || !state.roomCode) return;

        const hostPeerId = state.hostPeerId || (PEER_PREFIX + state.roomCode);
        if (state.peer && !state.peer.destroyed && state.peer.open) {
            attachGuestConnection(state.peer, hostPeerId);
        } else {
            await connectWebRtcAsGuest(Peer, hostPeerId);
        }
    }, 2000);
}

function connectWebRtcAsGuest(Peer, hostPeerId) {
    if (state.isConnectingGuest) return Promise.resolve(false);
    state.isConnectingGuest = true;
    state.hostPeerId = hostPeerId;

    return new Promise(resolve => {
        let resolved = false;
        const finish = () => {
            state.isConnectingGuest = false;
            if (!resolved) {
                resolved = true;
                resolve(false);
            }
        };

        if (state.peer) {
            try { state.peer.destroy(); } catch {}
            state.peer = null;
        }

        const guestPeer = new Peer(undefined, { config: { iceServers: ICE_SERVERS } });
        state.peer = guestPeer;

        guestPeer.on("open", () => {
            attachGuestConnection(guestPeer, hostPeerId, finish);
        });

        guestPeer.on("disconnected", () => {
            try { guestPeer.reconnect(); } catch {}
        });

        guestPeer.on("error", () => {
            scheduleGuestReconnect();
            finish();
        });
        setTimeout(() => {
            if (!resolved) {
                scheduleGuestReconnect();
                finish();
            }
        }, 8500);
    });
}

function tryClaimOrJoinWebRtc(Peer, code, forceCreate) {
    const hostPeerId = PEER_PREFIX + code;
    state.hostPeerId = hostPeerId;
    return new Promise(resolve => {
        let settled = false;
        const candidate = new Peer(hostPeerId, { config: { iceServers: ICE_SERVERS } });

        candidate.on("open", () => {
            if (settled) {
                try { candidate.destroy(); } catch {}
                return;
            }
            settled = true;
            state.peer = candidate;
            state.isHost = true;

            candidate.on("disconnected", () => {
                try { candidate.reconnect(); } catch {}
            });

            candidate.on("connection", conn => {
                conn._playerId = (conn.metadata && conn.metadata.playerId) || null;
                conn._outbox = [];
                state.guestConns.add(conn);

                conn.on("open", () => {
                    state.guestConns.add(conn);
                    while (conn._outbox && conn._outbox.length > 0) {
                        try { conn.send(conn._outbox.shift()); } catch {}
                    }
                    notifyPeerCount();
                });
                conn.on("data", data => handleIncomingEnvelope(data, conn));
                conn.on("close", () => {
                    state.guestConns.delete(conn);
                    notifyPeerCount();
                });
                conn.on("error", () => {
                    state.guestConns.delete(conn);
                    notifyPeerCount();
                });
            });

            resolve(true);
        });

        candidate.on("error", async err => {
            if (settled) return;
            if (err && err.type === "unavailable-id") {
                settled = true;
                try { candidate.destroy(); } catch {}
                state.isHost = false;
                await connectWebRtcAsGuest(Peer, hostPeerId);
                resolve(false);
            } else {
                settled = true;
                try { candidate.destroy(); } catch {}
                // Fallback sang BroadcastChannel nội bộ nếu không kết nối được signaling ngoài
                state.isHost = !!forceCreate;
                if (!state.isHost) {
                    scheduleGuestReconnect();
                }
                resolve(state.isHost);
            }
        });

        setTimeout(() => {
            if (!settled) {
                settled = true;
                try { candidate.destroy(); } catch {}
                state.isHost = !!forceCreate;
                if (!state.isHost) {
                    scheduleGuestReconnect();
                }
                resolve(state.isHost);
            }
        }, 8500);
    });
}

export async function connectRoom(roomCode, playerId, forceCreate, dotnetRef) {
    disconnectRoom();

    const code = normalizeCode(roomCode);
    if (!code) throw new Error("Mã phòng không hợp lệ.");

    state.roomCode = code;
    state.playerId = playerId;
    state.dotnetRef = dotnetRef;

    if (typeof BroadcastChannel !== "undefined") {
        state.bc = new BroadcastChannel("root-room-" + code);
    }

    // 1. Kiểm tra nhanh xem trên cùng trình duyệt đã có tab nào đang làm Host của #CODE chưa
    if (state.bc && !forceCreate) {
        const hasLocalHost = await probeLocalBroadcastHost(state.bc, playerId);
        if (hasLocalHost) {
            state.isHost = false;
            bindBroadcastChannel(state.bc);
            state.bc.postMessage({ _ctrl: "peer-hello", sender: playerId });
            setUrlRoomCode(code);
            startGuestJoinRetryLoop();
            return false;
        }
    }

    if (state.bc) {
        bindBroadcastChannel(state.bc);
    }

    // 2. Kết nối qua WebRTC P2P (PeerJS) để hỗ trợ nhiều người chơi khác thiết bị / khác mạng
    const Peer = await loadPeerJs();
    state.PeerCtor = Peer;
    let isHost = !!forceCreate;
    if (Peer) {
        isHost = await tryClaimOrJoinWebRtc(Peer, code, forceCreate);
    } else {
        state.isHost = true;
        isHost = true;
    }

    if (state.bc) {
        state.bc.postMessage({ _ctrl: "peer-hello", sender: playerId });
    }
    setUrlRoomCode(code);
    notifyPeerCount();
    if (!isHost) {
        startGuestJoinRetryLoop();
    }
    return isHost;
}

function startGuestJoinRetryLoop() {
    if (state.joinRetryTimer) {
        clearInterval(state.joinRetryTimer);
        state.joinRetryTimer = null;
    }
    state.receivedFromHost = false;
    let attempts = 0;
    state.joinRetryTimer = setInterval(() => {
        attempts++;
        if (state.isHost || state.receivedFromHost || !state.roomCode || attempts > 8) {
            clearInterval(state.joinRetryTimer);
            state.joinRetryTimer = null;
            return;
        }
        if (state.dotnetRef) {
            state.dotnetRef.invokeMethodAsync("OnTransportReconnected").catch(() => {});
        }
    }, 1200);
}

export function sendToHost(json) {
    const env = makeEnvelope("to-host", json);
    rememberId(env.msgId);

    if (state.bc) {
        state.bc.postMessage(env);
    }
    if (state.hostConn) {
        if (state.hostConn.open) {
            state.hostConn.send(env);
        } else {
            state.pendingToHost.push(env);
        }
    }
}

export function broadcastFromHost(json) {
    const env = makeEnvelope("broadcast", json);
    rememberId(env.msgId);

    if (state.bc) {
        state.bc.postMessage(env);
    }
    for (const conn of state.guestConns) {
        if (conn.open) {
            try { conn.send(env); } catch {}
        } else if (conn._outbox) {
            conn._outbox.push(env);
        }
    }
}

export function sendToPlayer(targetPlayerId, json) {
    const env = makeEnvelope("to-player", json, targetPlayerId);
    rememberId(env.msgId);

    if (state.bc) {
        state.bc.postMessage(env);
    }
    for (const conn of state.guestConns) {
        const metaId = conn._playerId || (conn.metadata && conn.metadata.playerId);
        if (!metaId || metaId === targetPlayerId) {
            if (conn.open) {
                try { conn.send(env); } catch {}
            } else if (conn._outbox) {
                conn._outbox.push(env);
            }
        }
    }
}

export function ensureGuestConnected() {
    if (state.isHost || !state.roomCode) return;
    if (state.localPeers.size > 0) return;
    if (!state.hostConn || !state.hostConn.open) {
        scheduleGuestReconnect();
    }
}

export function disconnectRoom() {
    if (state.joinRetryTimer) {
        clearInterval(state.joinRetryTimer);
        state.joinRetryTimer = null;
    }
    if (state.reconnectTimer) {
        clearTimeout(state.reconnectTimer);
        state.reconnectTimer = null;
    }
    state.isConnectingGuest = false;
    state.hostPeerId = null;
    state.receivedFromHost = false;
    if (state.bc) {
        try { state.bc.close(); } catch {}
        state.bc = null;
    }
    for (const conn of state.guestConns) {
        try { conn.close(); } catch {}
    }
    state.guestConns.clear();
    if (state.hostConn) {
        try { state.hostConn.close(); } catch {}
        state.hostConn = null;
    }
    if (state.peer) {
        try { state.peer.destroy(); } catch {}
        state.peer = null;
    }
    state.pendingToHost.length = 0;
    state.localPeers.clear();
    state.seenIds.clear();
    state.roomCode = null;
    state.isHost = false;
}
