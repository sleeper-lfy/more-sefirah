package com.castle.sefirah.presentation.devices

import android.content.res.Configuration
import android.graphics.BitmapFactory
import android.util.Base64
import androidx.compose.foundation.Image
import androidx.compose.foundation.gestures.detectTapGestures
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.input.pointer.pointerInput
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import sefirah.common.R
import sefirah.domain.model.PcWindowEntry

@Composable
internal fun PcWindowsDialog(client: PcWindowClient, onDismiss: () -> Unit) {
    val config = LocalConfiguration.current
    val landscape by rememberUpdatedState(config.orientation == Configuration.ORIENTATION_LANDSCAPE)
    var windows by remember { mutableStateOf<List<PcWindowEntry>?>(null) }
    var target by remember { mutableStateOf<PcWindowEntry?>(null) }
    var error by remember { mutableStateOf<String?>(null) }
    var refresh by remember { mutableStateOf(0) }

    LaunchedEffect(client, refresh) {
        val reply = client.send(client.request("list"))
        windows = reply.windows
        error = reply.error
    }

    val selected = target
    if (selected != null) {
        PcWindowSessionDialog(client, selected, landscape) {
            target = null
            refresh++
        }
    } else {
        AlertDialog(
            onDismissRequest = onDismiss,
            title = { Text(stringResource(R.string.pc_window_control)) },
            text = {
                val entries = windows
                when {
                    error != null -> Text(pcWindowError(error))
                    entries == null -> CircularProgressIndicator()
                    entries.isEmpty() -> Text(stringResource(R.string.pc_window_empty))
                    else -> LazyColumn(Modifier.heightIn(max = (config.screenHeightDp * 0.55f).dp)) {
                        items(entries, key = { it.id }) { window ->
                            TextButton(onClick = { target = window }, modifier = Modifier.fillMaxWidth()) {
                                Text(window.title, maxLines = 2)
                            }
                        }
                    }
                }
            },
            confirmButton = {
                TextButton(onClick = {
                    windows = null
                    error = null
                    refresh++
                }) { Text(stringResource(R.string.pc_window_refresh)) }
            },
            dismissButton = {
                TextButton(onClick = onDismiss) { Text(stringResource(R.string.cancel)) }
            },
        )
    }
}

private data class PreviewFrame(val id: String, val bitmap: ImageBitmap)

@Composable
private fun PcWindowSessionDialog(
    client: PcWindowClient,
    target: PcWindowEntry,
    landscape: Boolean,
    onDismiss: () -> Unit,
) {
    val currentLandscape by rememberUpdatedState(landscape)
    val scope = rememberCoroutineScope()
    var sessionId by remember { mutableStateOf<String?>(null) }
    var displayedFrame by remember { mutableStateOf<PreviewFrame?>(null) }
    var error by remember { mutableStateOf<String?>(null) }
    var clickInProgress by remember { mutableStateOf(false) }
    var clickFailed by remember { mutableStateOf(false) }

    LaunchedEffect(client, target.id) {
        val started = client.send(client.request("start").copy(windowId = target.id, landscape = currentLandscape))
        val session = started.sessionId
        if (session == null) {
            error = started.error ?: "window-unavailable"
            return@LaunchedEffect
        }
        sessionId = session
        try {
            while (true) {
                val response = client.send(client.request("frame").copy(sessionId = session, landscape = currentLandscape))
                val responseError = response.error
                if (responseError != null && responseError != "busy") {
                    error = responseError
                    displayedFrame = null
                    break
                }
                val encoded = response.image
                val frameId = response.frameId
                if (encoded != null && frameId != null) {
                    val bitmap = withContext(Dispatchers.Default) {
                        runCatching {
                            val bytes = Base64.decode(encoded, Base64.DEFAULT)
                            BitmapFactory.decodeByteArray(bytes, 0, bytes.size)?.asImageBitmap()
                        }.getOrNull()
                    }
                    if (bitmap == null) {
                        error = "window-unavailable"
                        break
                    }
                    displayedFrame = PreviewFrame(frameId, bitmap)
                }
                delay(400)
            }
        } finally {
            client.stop(session)
            sessionId = null
        }
    }

    val dialogHeight = (LocalConfiguration.current.screenHeightDp * 0.55f).dp
    AlertDialog(
        onDismissRequest = onDismiss,
        title = { Text(target.title, maxLines = 2) },
        text = {
            val frame = displayedFrame
            when {
                error != null -> Text(pcWindowError(error))
                frame == null -> CircularProgressIndicator()
                else -> BoxWithConstraints(Modifier.fillMaxWidth().heightIn(max = dialogHeight)) {
                    val ratio = frame.bitmap.width.toFloat() / frame.bitmap.height
                    val width = minOf(maxWidth, maxHeight * ratio)
                    val height = width / ratio
                    val shownFrame by rememberUpdatedState(frame)
                    Box(Modifier.fillMaxWidth(), contentAlignment = Alignment.Center) {
                        Image(
                            bitmap = frame.bitmap,
                            contentDescription = stringResource(R.string.pc_window_capture),
                            contentScale = ContentScale.FillBounds,
                            modifier = Modifier.size(width, height).pointerInput(client) {
                                detectTapGestures { tap ->
                                    val session = sessionId ?: return@detectTapGestures
                                    if (clickInProgress || size.width == 0 || size.height == 0) return@detectTapGestures
                                    val frameId = shownFrame.id
                                    val x = tap.x.toDouble() / size.width
                                    val y = tap.y.toDouble() / size.height
                                    clickInProgress = true
                                    scope.launch {
                                        try {
                                            val reply = client.send(client.request("click").copy(
                                                sessionId = session,
                                                frameId = frameId,
                                                x = x,
                                                y = y,
                                            ))
                                            clickFailed = reply.error != null
                                        } finally {
                                            clickInProgress = false
                                        }
                                    }
                                }
                            },
                        )
                    }
                }
            }
        },
        confirmButton = {
            TextButton(onClick = onDismiss) { Text(stringResource(R.string.pc_window_stop)) }
        },
        dismissButton = {
            if (clickFailed && error == null) Text(stringResource(R.string.pc_window_click_failed))
        },
    )
}

@Composable
private fun pcWindowError(error: String?): String = stringResource(when (error) {
    "not-authorized" -> R.string.pc_window_not_authorized
    "disconnected" -> R.string.pc_window_disconnected
    "no-response", "unsupported" -> R.string.pc_window_no_response
    "busy" -> R.string.pc_window_busy
    "refresh-list" -> R.string.pc_window_refresh_required
    "session-ended" -> R.string.pc_window_ended
    else -> R.string.pc_window_unavailable
})
