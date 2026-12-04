package sefirah.domain.interfaces

import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.flow.asSharedFlow
import sefirah.domain.model.PcWindowReply

/** Replies from the authenticated connection, scoped to their sending device. */
object PcWindowReplies {
    private val incoming = MutableSharedFlow<Pair<String, PcWindowReply>>()
    val messages = incoming.asSharedFlow()

    suspend fun receive(deviceId: String, reply: PcWindowReply) {
        incoming.emit(deviceId to reply)
    }
}
