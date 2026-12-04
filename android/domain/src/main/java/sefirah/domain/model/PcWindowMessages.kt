package sefirah.domain.model

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable

@Serializable
@SerialName("PcWindowRequest")
data class PcWindowRequest(
    val requestId: String,
    val operation: String,
    val windowId: String? = null,
    val sessionId: String? = null,
    val landscape: Boolean = false,
    val frameId: String? = null,
    val x: Double? = null,
    val y: Double? = null,
) : SocketMessage()

@Serializable
@SerialName("PcWindowReply")
data class PcWindowReply(
    val requestId: String,
    val error: String? = null,
    val windows: List<PcWindowEntry>? = null,
    val sessionId: String? = null,
    val frameId: String? = null,
    val image: String? = null,
) : SocketMessage()

@Serializable
data class PcWindowEntry(val id: String, val title: String)
