package com.castle.sefirah.presentation.devices

import kotlinx.coroutines.CoroutineStart
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.withTimeoutOrNull
import sefirah.domain.interfaces.NetworkManager
import sefirah.domain.interfaces.PcWindowReplies
import sefirah.domain.model.PcWindowReply
import sefirah.domain.model.PcWindowRequest
import java.util.UUID

internal class PcWindowClient(
    private val network: NetworkManager,
    private val deviceId: String,
) {
    fun request(operation: String) =
        PcWindowRequest(UUID.randomUUID().toString().replace("-", ""), operation)

    suspend fun send(request: PcWindowRequest): PcWindowReply = coroutineScope {
        val result = async(start = CoroutineStart.UNDISPATCHED) {
            PcWindowReplies.messages.first { (sender, reply) ->
                sender == deviceId && reply.requestId == request.requestId
            }.second
        }
        try {
            if (!network.sendMessage(deviceId, request)) {
                PcWindowReply(request.requestId, error = "disconnected")
            } else {
                withTimeoutOrNull(5000) { result.await() }
                    ?: PcWindowReply(request.requestId, error = "no-response")
            }
        } finally {
            result.cancel()
        }
    }

    fun stop(sessionId: String) {
        network.sendMessage(deviceId, request("stop").copy(sessionId = sessionId))
    }
}
