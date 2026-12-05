package com.tiebadesk.android

import android.content.ClipData
import android.content.ClipboardManager
import android.content.Context
import android.content.Intent
import android.net.Uri
import android.os.Bundle
import android.provider.OpenableColumns
import android.widget.Toast
import androidx.activity.ComponentActivity
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.animation.AnimatedVisibility
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyRow
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.text.selection.SelectionContainer
import androidx.compose.foundation.verticalScroll
import androidx.compose.material.icons.Icons
import androidx.compose.material.icons.automirrored.rounded.OpenInNew
import androidx.compose.material.icons.rounded.Close
import androidx.compose.material.icons.rounded.ContentCopy
import androidx.compose.material.icons.rounded.Download
import androidx.compose.material.icons.rounded.FolderOpen
import androidx.compose.material.icons.rounded.PlayArrow
import androidx.compose.material.icons.rounded.Refresh
import androidx.compose.material.icons.rounded.Search
import androidx.compose.material.icons.rounded.Share
import androidx.compose.material.icons.rounded.Stop
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.FilterChip
import androidx.compose.material3.FilterChipDefaults
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.ModalBottomSheet
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.OutlinedTextFieldDefaults
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Surface
import androidx.compose.material3.Switch
import androidx.compose.material3.SwitchDefaults
import androidx.compose.material3.Text
import androidx.compose.material3.rememberModalBottomSheetState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.collectAsState
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.geometry.CornerRadius
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Brush
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalFocusManager
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.core.content.FileProvider
import androidx.lifecycle.viewmodel.compose.viewModel
import com.tiebadesk.android.core.ForumGroup
import com.tiebadesk.android.core.ReplyRecord
import com.tiebadesk.android.core.Reports
import com.tiebadesk.android.core.WorkbookReport
import com.tiebadesk.android.ui.DeskUiState
import com.tiebadesk.android.ui.DeskViewModel
import com.tiebadesk.android.ui.NeonCatTheme
import com.tiebadesk.android.ui.NeonColors
import com.tiebadesk.android.ui.StatusTone
import com.tiebadesk.android.ui.ViewTab
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import java.io.File
import java.io.FileOutputStream

class MainActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContent {
            NeonCatTheme {
                TiebaDeskApp()
            }
        }
    }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun TiebaDeskApp(vm: DeskViewModel = viewModel()) {
    val state by vm.state.collectAsState()
    val context = LocalContext.current
    val focusManager = LocalFocusManager.current
    val scope = rememberCoroutineScope()

    var selectedReply by remember { mutableStateOf<ReplyRecord?>(null) }
    var showExportMenu by remember { mutableStateOf(false) }

    val openCsvLauncher = rememberLauncherForActivityResult(
        ActivityResultContracts.OpenDocument()
    ) { uri ->
        if (uri != null) {
            val name = queryFileName(context, uri) ?: "已导入.csv"
            vm.importCsv({ context.contentResolver.openInputStream(uri) }, name)
        }
    }

    val saveCsvLauncher = rememberLauncherForActivityResult(
        ActivityResultContracts.CreateDocument("text/csv")
    ) { uri ->
        if (uri != null) {
            vm.exportCsv({ context.contentResolver.openOutputStream(uri) }) { msg ->
                Toast.makeText(context, msg, Toast.LENGTH_SHORT).show()
            }
        }
    }

    val saveExcelLauncher = rememberLauncherForActivityResult(
        ActivityResultContracts.CreateDocument("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")
    ) { uri ->
        if (uri != null) {
            vm.exportExcel(
                templateProvider = { context.assets.open("desk-template.xlsx") },
                outputProvider = { context.contentResolver.openOutputStream(uri) }
            ) { msg ->
                Toast.makeText(context, msg, Toast.LENGTH_SHORT).show()
            }
        }
    }

    fun shareFile(asExcel: Boolean) {
        val snapshot = state.records
        if (snapshot.isEmpty()) return
        scope.launch {
            try {
                val outFile = withContext(Dispatchers.IO) {
                    val dir = File(context.cacheDir, "exports").apply { mkdirs() }
                    val ext = if (asExcel) "xlsx" else "csv"
                    val file = File(dir, "${state.fileLabel}_工作簿.$ext")
                    if (asExcel) {
                        context.assets.open("desk-template.xlsx").use { tpl ->
                            FileOutputStream(file).use { out -> WorkbookReport.save(tpl, snapshot, out) }
                        }
                    } else {
                        FileOutputStream(file).use { out -> Reports.writeDetailCsv(snapshot, out, true) }
                    }
                    file
                }
                val shareUri = FileProvider.getUriForFile(context, "${context.packageName}.fileprovider", outFile)
                val mime = if (asExcel) {
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
                } else {
                    "text/csv"
                }
                val intent = Intent(Intent.ACTION_SEND).apply {
                    type = mime
                    putExtra(Intent.EXTRA_STREAM, shareUri)
                    addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION)
                }
                context.startActivity(Intent.createChooser(intent, "分享导出文件"))
            } catch (e: Exception) {
                Toast.makeText(context, "分享失败：${e.message}", Toast.LENGTH_SHORT).show()
            }
        }
    }

    Scaffold(
        containerColor = NeonColors.Canvas,
        topBar = {
            HeaderBar(
                isBusy = state.isBusy,
                hasData = state.records.isNotEmpty(),
                showExportMenu = showExportMenu,
                onToggleExportMenu = { showExportMenu = it },
                onOpenCsv = { openCsvLauncher.launch(arrayOf("text/*", "application/octet-stream")) },
                onRecheck = { vm.recheckGrades() },
                onExportExcel = {
                    showExportMenu = false
                    saveExcelLauncher.launch("${state.fileLabel}_工作簿.xlsx")
                },
                onExportCsv = {
                    showExportMenu = false
                    saveCsvLauncher.launch("${state.fileLabel}.csv")
                },
                onShareExcel = {
                    showExportMenu = false
                    shareFile(asExcel = true)
                },
                onShareCsv = {
                    showExportMenu = false
                    shareFile(asExcel = false)
                }
            )
        },
        bottomBar = {
            StatusFooter(state = state)
        }
    ) { innerPadding ->
        LazyColumn(
            modifier = Modifier
                .fillMaxSize()
                .padding(innerPadding),
            contentPadding = PaddingValues(horizontal = 14.dp, vertical = 12.dp),
            verticalArrangement = Arrangement.spacedBy(10.dp)
        ) {
            item(key = "collect-card") {
                CollectCard(
                    state = state,
                    onTargetChange = vm::setTargetInput,
                    onVerifyToggle = vm::setVerifyGrades,
                    onStart = {
                        focusManager.clearFocus()
                        vm.startCollect()
                    },
                    onStop = vm::stopTask
                )
            }

            item(key = "kpi-row") {
                KpiGrid(state = state)
            }

            item(key = "filter-bar") {
                FilterControlsCard(
                    state = state,
                    onTabChange = vm::setTab,
                    onSearchChange = vm::setSearchQuery,
                    onForumSelect = vm::setSelectedForum,
                    onOnlyMissingToggle = vm::setOnlyMissing
                )
            }

            if (state.tab == ViewTab.FORUMS) {
                val groups = state.visibleGroups
                if (groups.isEmpty()) {
                    item(key = "empty-forums") {
                        EmptyStateCard(hasData = state.records.isNotEmpty())
                    }
                } else {
                    items(groups, key = { "forum:${it.name}" }) { group ->
                        ForumGroupCard(
                            group = group,
                            onClick = { vm.openForumDetail(group.name) }
                        )
                    }
                }
            } else {
                val replies = state.visibleReplies
                if (replies.isEmpty()) {
                    item(key = "empty-posts") {
                        EmptyStateCard(hasData = state.records.isNotEmpty())
                    }
                } else {
                    items(replies, key = { "reply:${it.pid}" }) { reply ->
                        ReplyItemCard(
                            reply = reply,
                            onClick = { selectedReply = reply }
                        )
                    }
                }
            }

            item(key = "bottom-space") {
                Spacer(modifier = Modifier.height(6.dp))
            }
        }
    }

    val activeReply = selectedReply
    if (activeReply != null) {
        ReplyDetailSheet(
            reply = activeReply,
            onDismiss = { selectedReply = null },
            onCopy = { text ->
                val cm = context.getSystemService(Context.CLIPBOARD_SERVICE) as ClipboardManager
                cm.setPrimaryClip(ClipData.newPlainText("贴吧回复正文", text))
                Toast.makeText(context, "已复制发言正文", Toast.LENGTH_SHORT).show()
            },
            onOpenUrl = { url ->
                if (Reports.isPublicTiebaLink(url)) {
                    try {
                        context.startActivity(Intent(Intent.ACTION_VIEW, Uri.parse(url)))
                    } catch (e: Exception) {
                        Toast.makeText(context, "无法打开浏览器：${e.message}", Toast.LENGTH_SHORT).show()
                    }
                }
            }
        )
    }
}

@Composable
private fun HeaderBar(
    isBusy: Boolean,
    hasData: Boolean,
    showExportMenu: Boolean,
    onToggleExportMenu: (Boolean) -> Unit,
    onOpenCsv: () -> Unit,
    onRecheck: () -> Unit,
    onExportExcel: () -> Unit,
    onExportCsv: () -> Unit,
    onShareExcel: () -> Unit,
    onShareCsv: () -> Unit
) {
    Surface(
        color = NeonColors.Surface,
        shadowElevation = 0.dp
    ) {
        Column(modifier = Modifier.statusBarsPadding()) {
            Row(
                modifier = Modifier
                    .fillMaxWidth()
                    .padding(horizontal = 14.dp, vertical = 10.dp),
                verticalAlignment = Alignment.CenterVertically
            ) {
                NeonCatBadgeIcon(modifier = Modifier.size(36.dp))
                Spacer(modifier = Modifier.width(10.dp))
                Column(modifier = Modifier.weight(1f)) {
                    Row(verticalAlignment = Alignment.CenterVertically) {
                        Text(
                            text = "贴吧回复工作台",
                            fontSize = 15.5.sp,
                            fontWeight = FontWeight.Bold,
                            color = NeonColors.Ink,
                            maxLines = 1,
                            softWrap = false,
                            overflow = TextOverflow.Ellipsis,
                            modifier = Modifier.weight(1f, fill = false)
                        )
                        Spacer(modifier = Modifier.width(6.dp))
                        PillTag(
                            text = "氖猫版",
                            fg = NeonColors.Brand,
                            bg = NeonColors.BrandTint,
                            border = NeonColors.BrandBorder
                        )
                    }
                    Text(
                        text = "同吧复用 · 客户端协议 · Excel 导出",
                        fontSize = 11.sp,
                        color = NeonColors.Muted,
                        maxLines = 1,
                        overflow = TextOverflow.Ellipsis
                    )
                }

                IconButton(onClick = onOpenCsv, enabled = !isBusy, modifier = Modifier.size(38.dp)) {
                    Icon(
                        imageVector = Icons.Rounded.FolderOpen,
                        contentDescription = "打开 CSV",
                        tint = if (!isBusy) NeonColors.InkSoft else NeonColors.Faint
                    )
                }
                IconButton(onClick = onRecheck, enabled = !isBusy && hasData, modifier = Modifier.size(38.dp)) {
                    Icon(
                        imageVector = Icons.Rounded.Refresh,
                        contentDescription = "补查等级",
                        tint = if (!isBusy && hasData) NeonColors.InkSoft else NeonColors.Faint
                    )
                }
                Box {
                    IconButton(onClick = { onToggleExportMenu(true) }, enabled = !isBusy && hasData, modifier = Modifier.size(38.dp)) {
                        Icon(
                            imageVector = Icons.Rounded.Download,
                            contentDescription = "导出",
                            tint = if (!isBusy && hasData) NeonColors.Emerald else NeonColors.Faint
                        )
                    }
                    DropdownMenu(
                        expanded = showExportMenu,
                        onDismissRequest = { onToggleExportMenu(false) }
                    ) {
                        DropdownMenuItem(
                            text = { Text("导出 Excel 工作簿 (.xlsx)") },
                            leadingIcon = { Icon(Icons.Rounded.Download, contentDescription = null, tint = NeonColors.Emerald) },
                            onClick = onExportExcel
                        )
                        DropdownMenuItem(
                            text = { Text("导出明细 CSV (.csv)") },
                            leadingIcon = { Icon(Icons.Rounded.Download, contentDescription = null, tint = NeonColors.Brand) },
                            onClick = onExportCsv
                        )
                        HorizontalDivider()
                        DropdownMenuItem(
                            text = { Text("分享 Excel 到其他应用") },
                            leadingIcon = { Icon(Icons.Rounded.Share, contentDescription = null, tint = NeonColors.Emerald) },
                            onClick = onShareExcel
                        )
                        DropdownMenuItem(
                            text = { Text("分享 CSV 到其他应用") },
                            leadingIcon = { Icon(Icons.Rounded.Share, contentDescription = null, tint = NeonColors.Brand) },
                            onClick = onShareCsv
                        )
                    }
                }
            }
            HorizontalDivider(color = NeonColors.Border, thickness = 1.dp)
        }
    }
}

@Composable
private fun NeonCatBadgeIcon(modifier: Modifier = Modifier) {
    Canvas(modifier = modifier) {
        val w = size.width
        val h = size.height
        drawRoundRect(
            brush = Brush.linearGradient(
                colors = listOf(NeonColors.Brand, NeonColors.BrandCyan),
                start = Offset.Zero,
                end = Offset(w, h)
            ),
            cornerRadius = CornerRadius(w * 0.26f, h * 0.26f)
        )
        val head = Path().apply {
            moveTo(w * 0.25f, h * 0.44f)
            lineTo(w * 0.27f, h * 0.23f)
            lineTo(w * 0.42f, h * 0.34f)
            lineTo(w * 0.58f, h * 0.34f)
            lineTo(w * 0.73f, h * 0.23f)
            lineTo(w * 0.75f, h * 0.44f)
            lineTo(w * 0.78f, h * 0.62f)
            lineTo(w * 0.66f, h * 0.76f)
            lineTo(w * 0.50f, h * 0.79f)
            lineTo(w * 0.34f, h * 0.76f)
            lineTo(w * 0.22f, h * 0.62f)
            close()
        }
        drawPath(head, color = Color(0xF5FFFFFF))
        val eyeR = w * 0.058f
        drawCircle(NeonColors.Brand, radius = eyeR, center = Offset(w * 0.37f, h * 0.54f))
        drawCircle(NeonColors.Brand, radius = eyeR, center = Offset(w * 0.63f, h * 0.54f))
        drawCircle(NeonColors.BrandCyan, radius = w * 0.042f, center = Offset(w * 0.50f, h * 0.63f))
    }
}

@Composable
private fun CollectCard(
    state: DeskUiState,
    onTargetChange: (String) -> Unit,
    onVerifyToggle: (Boolean) -> Unit,
    onStart: () -> Unit,
    onStop: () -> Unit
) {
    Surface(
        shape = RoundedCornerShape(14.dp),
        color = NeonColors.Surface,
        border = BorderStroke(1.dp, NeonColors.Border)
    ) {
        Column(modifier = Modifier.padding(14.dp)) {
            Text(
                text = "目标账号",
                fontSize = 13.sp,
                fontWeight = FontWeight.SemiBold,
                color = NeonColors.Ink
            )
            Spacer(modifier = Modifier.height(8.dp))
            OutlinedTextField(
                value = state.targetInput,
                onValueChange = onTargetChange,
                enabled = !state.isBusy,
                singleLine = true,
                placeholder = {
                    Text(
                        text = "粘贴个人主页链接、tb. portrait 或百度用户名",
                        fontSize = 13.sp,
                        color = NeonColors.Faint,
                        maxLines = 1,
                        overflow = TextOverflow.Ellipsis
                    )
                },
                trailingIcon = {
                    if (state.targetInput.isNotEmpty() && !state.isBusy) {
                        IconButton(onClick = { onTargetChange("") }) {
                            Icon(Icons.Rounded.Close, contentDescription = "清空", tint = NeonColors.Muted)
                        }
                    }
                },
                shape = RoundedCornerShape(10.dp),
                colors = OutlinedTextFieldDefaults.colors(
                    focusedBorderColor = NeonColors.Brand,
                    unfocusedBorderColor = NeonColors.BorderStrong,
                    focusedContainerColor = NeonColors.Surface,
                    unfocusedContainerColor = NeonColors.SurfaceAlt
                ),
                keyboardOptions = KeyboardOptions(imeAction = ImeAction.Search),
                keyboardActions = KeyboardActions(onSearch = { onStart() }),
                modifier = Modifier.fillMaxWidth()
            )
            Spacer(modifier = Modifier.height(10.dp))
            Row(
                modifier = Modifier.fillMaxWidth(),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.SpaceBetween
            ) {
                Row(
                    verticalAlignment = Alignment.CenterVertically,
                    modifier = Modifier.clickable(enabled = !state.isBusy) { onVerifyToggle(!state.verifyGrades) }
                ) {
                    Switch(
                        checked = state.verifyGrades,
                        onCheckedChange = onVerifyToggle,
                        enabled = !state.isBusy,
                        colors = SwitchDefaults.colors(
                            checkedThumbColor = Color.White,
                            checkedTrackColor = NeonColors.Brand
                        )
                    )
                    Spacer(modifier = Modifier.width(8.dp))
                    Text(
                        text = "核验作者吧等级",
                        fontSize = 13.sp,
                        color = NeonColors.InkSoft
                    )
                }

                if (!state.isBusy) {
                    Button(
                        onClick = onStart,
                        shape = RoundedCornerShape(10.dp),
                        colors = ButtonDefaults.buttonColors(containerColor = NeonColors.Brand),
                        contentPadding = PaddingValues(horizontal = 18.dp, vertical = 10.dp)
                    ) {
                        Icon(Icons.Rounded.PlayArrow, contentDescription = null, modifier = Modifier.size(18.dp))
                        Spacer(modifier = Modifier.width(4.dp))
                        Text("开始采集", fontWeight = FontWeight.SemiBold, fontSize = 14.sp)
                    }
                } else {
                    OutlinedButton(
                        onClick = onStop,
                        shape = RoundedCornerShape(10.dp),
                        border = BorderStroke(1.dp, NeonColors.RoseBorder),
                        colors = ButtonDefaults.outlinedButtonColors(
                            containerColor = NeonColors.RoseTint,
                            contentColor = NeonColors.Rose
                        ),
                        contentPadding = PaddingValues(horizontal = 18.dp, vertical = 10.dp)
                    ) {
                        Icon(Icons.Rounded.Stop, contentDescription = null, modifier = Modifier.size(18.dp))
                        Spacer(modifier = Modifier.width(4.dp))
                        Text("停止采集", fontWeight = FontWeight.SemiBold, fontSize = 14.sp)
                    }
                }
            }
            AnimatedVisibility(visible = state.isBusy) {
                LinearProgressIndicator(
                    modifier = Modifier
                        .fillMaxWidth()
                        .padding(top = 10.dp)
                        .height(3.dp)
                        .clip(CircleShape),
                    color = NeonColors.Brand,
                    trackColor = NeonColors.BrandTint
                )
            }
        }
    }
}

@Composable
private fun KpiGrid(state: DeskUiState) {
    Row(
        modifier = Modifier.fillMaxWidth(),
        horizontalArrangement = Arrangement.spacedBy(8.dp)
    ) {
        KpiCard(
            label = "公开回复",
            value = state.totalCount.toString(),
            accent = NeonColors.Brand,
            valueColor = NeonColors.Ink,
            modifier = Modifier.weight(1f)
        )
        KpiCard(
            label = "涉及贴吧",
            value = state.forumCount.toString(),
            accent = NeonColors.BrandCyan,
            valueColor = NeonColors.Ink,
            modifier = Modifier.weight(1f)
        )
        KpiCard(
            label = "有等级",
            value = state.gradedCount.toString(),
            badge = state.gradeRateText,
            accent = NeonColors.Emerald,
            valueColor = NeonColors.Emerald,
            modifier = Modifier.weight(1f)
        )
        KpiCard(
            label = "缺等级",
            value = state.missingCount.toString(),
            accent = NeonColors.Amber,
            valueColor = if (state.missingCount > 0) NeonColors.Amber else NeonColors.Faint,
            modifier = Modifier.weight(1f)
        )
    }
}

@Composable
private fun KpiCard(
    label: String,
    value: String,
    accent: Color,
    valueColor: Color,
    badge: String = "",
    modifier: Modifier = Modifier
) {
    Surface(
        modifier = modifier,
        shape = RoundedCornerShape(12.dp),
        color = NeonColors.Surface,
        border = BorderStroke(1.dp, NeonColors.Border)
    ) {
        Column {
            Box(
                modifier = Modifier
                    .fillMaxWidth()
                    .height(3.dp)
                    .background(accent)
            )
            Column(modifier = Modifier.padding(horizontal = 10.dp, vertical = 9.dp)) {
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.SpaceBetween,
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    Text(
                        text = label,
                        fontSize = 11.sp,
                        color = NeonColors.Muted,
                        maxLines = 1
                    )
                    if (badge.isNotEmpty()) {
                        Text(
                            text = badge,
                            fontSize = 10.sp,
                            fontWeight = FontWeight.Bold,
                            color = NeonColors.Emerald
                        )
                    }
                }
                Spacer(modifier = Modifier.height(3.dp))
                Text(
                    text = value,
                    fontSize = 20.sp,
                    fontWeight = FontWeight.Bold,
                    color = valueColor,
                    maxLines = 1
                )
            }
        }
    }
}

@Composable
private fun FilterControlsCard(
    state: DeskUiState,
    onTabChange: (ViewTab) -> Unit,
    onSearchChange: (String) -> Unit,
    onForumSelect: (String?) -> Unit,
    onOnlyMissingToggle: (Boolean) -> Unit
) {
    Surface(
        shape = RoundedCornerShape(14.dp),
        color = NeonColors.Surface,
        border = BorderStroke(1.dp, NeonColors.Border)
    ) {
        Column(modifier = Modifier.padding(12.dp), verticalArrangement = Arrangement.spacedBy(10.dp)) {
            // Segmented switcher
            Row(
                modifier = Modifier
                    .fillMaxWidth()
                    .clip(RoundedCornerShape(10.dp))
                    .background(NeonColors.SegmentTrack)
                    .padding(3.dp)
            ) {
                SegmentItem(
                    text = "按吧汇总 (${state.groups.size})",
                    selected = state.tab == ViewTab.FORUMS,
                    onClick = { onTabChange(ViewTab.FORUMS) },
                    modifier = Modifier.weight(1f)
                )
                SegmentItem(
                    text = "发言明细 (${state.records.size})",
                    selected = state.tab == ViewTab.POSTS,
                    onClick = { onTabChange(ViewTab.POSTS) },
                    modifier = Modifier.weight(1f)
                )
            }

            // Search input
            OutlinedTextField(
                value = state.searchQuery,
                onValueChange = onSearchChange,
                singleLine = true,
                leadingIcon = {
                    Icon(Icons.Rounded.Search, contentDescription = null, tint = NeonColors.Muted, modifier = Modifier.size(18.dp))
                },
                trailingIcon = {
                    if (state.searchQuery.isNotEmpty()) {
                        IconButton(onClick = { onSearchChange("") }) {
                            Icon(Icons.Rounded.Close, contentDescription = "清除", tint = NeonColors.Muted, modifier = Modifier.size(18.dp))
                        }
                    }
                },
                placeholder = { Text("搜索吧名、帖子标题或发言内容", fontSize = 13.sp, color = NeonColors.Faint) },
                shape = RoundedCornerShape(10.dp),
                colors = OutlinedTextFieldDefaults.colors(
                    focusedBorderColor = NeonColors.Brand,
                    unfocusedBorderColor = NeonColors.Border,
                    focusedContainerColor = NeonColors.Surface,
                    unfocusedContainerColor = NeonColors.SurfaceAlt
                ),
                modifier = Modifier.fillMaxWidth()
            )

            // Horizontal filter chips (onlyMissing + top forums)
            if (state.groups.isNotEmpty()) {
                LazyRow(
                    horizontalArrangement = Arrangement.spacedBy(6.dp),
                    verticalAlignment = Alignment.CenterVertically
                ) {
                    if (state.tab == ViewTab.POSTS) {
                        item(key = "chip-missing") {
                            FilterChip(
                                selected = state.onlyMissing,
                                onClick = { onOnlyMissingToggle(!state.onlyMissing) },
                                label = { Text("仅缺等级", fontSize = 12.sp) },
                                colors = FilterChipDefaults.filterChipColors(
                                    selectedContainerColor = NeonColors.AmberTint,
                                    selectedLabelColor = NeonColors.Amber
                                )
                            )
                        }
                    }
                    item(key = "chip-all") {
                        FilterChip(
                            selected = state.selectedForum == null,
                            onClick = { onForumSelect(null) },
                            label = { Text("全部贴吧", fontSize = 12.sp) },
                            colors = FilterChipDefaults.filterChipColors(
                                selectedContainerColor = NeonColors.BrandTint,
                                selectedLabelColor = NeonColors.Brand
                            )
                        )
                    }
                    items(state.groups.take(30), key = { "chip:${it.name}" }) { g ->
                        FilterChip(
                            selected = state.selectedForum == g.name,
                            onClick = { onForumSelect(if (state.selectedForum == g.name) null else g.name) },
                            label = { Text("${g.displayName} (${g.replies.size})", fontSize = 12.sp) },
                            colors = FilterChipDefaults.filterChipColors(
                                selectedContainerColor = NeonColors.BrandTint,
                                selectedLabelColor = NeonColors.Brand
                            )
                        )
                    }
                }
            }
        }
    }
}

@Composable
private fun SegmentItem(
    text: String,
    selected: Boolean,
    onClick: () -> Unit,
    modifier: Modifier = Modifier
) {
    Box(
        modifier = modifier
            .clip(RoundedCornerShape(8.dp))
            .background(if (selected) NeonColors.Surface else Color.Transparent)
            .then(if (selected) Modifier.border(1.dp, NeonColors.Border, RoundedCornerShape(8.dp)) else Modifier)
            .clickable(onClick = onClick)
            .padding(vertical = 8.dp),
        contentAlignment = Alignment.Center
    ) {
        Text(
            text = text,
            fontSize = 13.sp,
            fontWeight = if (selected) FontWeight.Bold else FontWeight.Medium,
            color = if (selected) NeonColors.Brand else NeonColors.Muted
        )
    }
}

@Composable
private fun ForumGroupCard(group: ForumGroup, onClick: () -> Unit) {
    Surface(
        modifier = Modifier
            .fillMaxWidth()
            .clickable(onClick = onClick),
        shape = RoundedCornerShape(12.dp),
        color = NeonColors.Surface,
        border = BorderStroke(1.dp, NeonColors.Border)
    ) {
        Column(modifier = Modifier.padding(horizontal = 14.dp, vertical = 12.dp)) {
            Row(
                modifier = Modifier.fillMaxWidth(),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.SpaceBetween
            ) {
                Text(
                    text = group.displayName,
                    fontSize = 15.sp,
                    fontWeight = FontWeight.Bold,
                    color = NeonColors.Ink,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis,
                    modifier = Modifier.weight(1f)
                )
                Spacer(modifier = Modifier.width(8.dp))
                if (group.levelsText.isNotEmpty()) {
                    PillTag(
                        text = "Lv.${group.levelsText}",
                        fg = NeonColors.Emerald,
                        bg = NeonColors.EmeraldTint,
                        border = NeonColors.EmeraldBorder
                    )
                } else {
                    PillTag(
                        text = "等级缺失",
                        fg = NeonColors.Amber,
                        bg = NeonColors.AmberTint,
                        border = NeonColors.AmberBorder
                    )
                }
            }
            Spacer(modifier = Modifier.height(6.dp))
            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.SpaceBetween,
                verticalAlignment = Alignment.CenterVertically
            ) {
                Row(horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                    Text("回复 ${group.replies.size}", fontSize = 12.sp, fontWeight = FontWeight.SemiBold, color = NeonColors.InkSoft)
                    Text("有等级 ${group.gradedCount}", fontSize = 12.sp, color = NeonColors.Emerald)
                    if (group.missingCount > 0) {
                        Text("缺等级 ${group.missingCount}", fontSize = 12.sp, color = NeonColors.Amber)
                    }
                }
                Text(
                    text = group.latestTime,
                    fontSize = 11.sp,
                    color = NeonColors.Faint
                )
            }
        }
    }
}

@Composable
private fun ReplyItemCard(reply: ReplyRecord, onClick: () -> Unit) {
    Surface(
        modifier = Modifier
            .fillMaxWidth()
            .clickable(onClick = onClick),
        shape = RoundedCornerShape(12.dp),
        color = NeonColors.Surface,
        border = BorderStroke(1.dp, NeonColors.Border)
    ) {
        Column(modifier = Modifier.padding(horizontal = 14.dp, vertical = 12.dp)) {
            Row(
                modifier = Modifier.fillMaxWidth(),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.SpaceBetween
            ) {
                Row(
                    verticalAlignment = Alignment.CenterVertically,
                    horizontalArrangement = Arrangement.spacedBy(6.dp),
                    modifier = Modifier.weight(1f)
                ) {
                    Text(
                        text = reply.displayForum,
                        fontSize = 13.sp,
                        fontWeight = FontWeight.Bold,
                        color = NeonColors.Ink,
                        maxLines = 1,
                        overflow = TextOverflow.Ellipsis
                    )
                    PillTag(
                        text = if (reply.hasGrade) "Lv.${reply.level}" else "缺失",
                        fg = if (reply.hasGrade) NeonColors.Emerald else NeonColors.Amber,
                        bg = if (reply.hasGrade) NeonColors.EmeraldTint else NeonColors.AmberTint,
                        border = if (reply.hasGrade) NeonColors.EmeraldBorder else NeonColors.AmberBorder
                    )
                    PillTag(
                        text = reply.type,
                        fg = NeonColors.Muted,
                        bg = NeonColors.SurfaceAlt,
                        border = NeonColors.Border
                    )
                }
                Spacer(modifier = Modifier.width(6.dp))
                Text(text = reply.time.take(16), fontSize = 11.sp, color = NeonColors.Faint)
            }
            Spacer(modifier = Modifier.height(7.dp))
            Text(
                text = reply.content.ifBlank { "（无文本内容）" },
                fontSize = 14.sp,
                lineHeight = 20.sp,
                color = NeonColors.Ink,
                maxLines = 3,
                overflow = TextOverflow.Ellipsis
            )
            if (reply.title.isNotBlank()) {
                Spacer(modifier = Modifier.height(5.dp))
                Text(
                    text = "原帖：${reply.title}",
                    fontSize = 11.5.sp,
                    color = NeonColors.Muted,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis
                )
            }
            if (reply.levelSource.isNotBlank()) {
                Spacer(modifier = Modifier.height(3.dp))
                Text(
                    text = reply.levelSource,
                    fontSize = 11.sp,
                    color = NeonColors.Faint,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis
                )
            }
        }
    }
}

@Composable
private fun EmptyStateCard(hasData: Boolean) {
    Surface(
        modifier = Modifier.fillMaxWidth(),
        shape = RoundedCornerShape(14.dp),
        color = NeonColors.Surface,
        border = BorderStroke(1.dp, NeonColors.Border)
    ) {
        Column(
            modifier = Modifier
                .fillMaxWidth()
                .padding(horizontal = 20.dp, vertical = 42.dp),
            horizontalAlignment = Alignment.CenterHorizontally
        ) {
            Text(
                text = if (hasData) "没有匹配的记录" else "等待开始采集",
                fontSize = 15.sp,
                fontWeight = FontWeight.SemiBold,
                color = NeonColors.InkSoft
            )
            Spacer(modifier = Modifier.height(6.dp))
            Text(
                text = if (hasData) "试试清空搜索关键词或切换贴吧筛选" else "输入个人主页链接或用户名开始采集，或点击右上角打开本地 CSV",
                fontSize = 12.5.sp,
                color = NeonColors.Muted
            )
        }
    }
}

@Composable
private fun StatusFooter(state: DeskUiState) {
    val dotColor = when (state.statusTone) {
        StatusTone.READY, StatusTone.SUCCESS -> NeonColors.Emerald
        StatusTone.BUSY -> NeonColors.Brand
        StatusTone.WARN -> NeonColors.Amber
        StatusTone.ERROR -> NeonColors.Rose
    }
    Surface(color = NeonColors.Surface) {
        Column(modifier = Modifier.navigationBarsPadding()) {
            HorizontalDivider(color = NeonColors.Border, thickness = 1.dp)
            Row(
                modifier = Modifier
                    .fillMaxWidth()
                    .padding(horizontal = 14.dp, vertical = 10.dp),
                verticalAlignment = Alignment.CenterVertically
            ) {
                Box(
                    modifier = Modifier
                        .size(8.dp)
                        .clip(CircleShape)
                        .background(dotColor)
                )
                Spacer(modifier = Modifier.width(8.dp))
                Text(
                    text = state.statusText,
                    fontSize = 12.sp,
                    color = NeonColors.InkSoft,
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis,
                    modifier = Modifier.weight(1f)
                )
            }
        }
    }
}

@Composable
private fun PillTag(text: String, fg: Color, bg: Color, border: Color) {
    Box(
        modifier = Modifier
            .clip(CircleShape)
            .background(bg)
            .border(1.dp, border, CircleShape)
            .padding(horizontal = 7.dp, vertical = 2.dp)
    ) {
        Text(
            text = text,
            fontSize = 10.5.sp,
            fontWeight = FontWeight.Bold,
            color = fg,
            maxLines = 1,
            softWrap = false
        )
    }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun ReplyDetailSheet(
    reply: ReplyRecord,
    onDismiss: () -> Unit,
    onCopy: (String) -> Unit,
    onOpenUrl: (String) -> Unit
) {
    val sheetState = rememberModalBottomSheetState(skipPartiallyExpanded = true)
    ModalBottomSheet(
        onDismissRequest = onDismiss,
        sheetState = sheetState,
        containerColor = NeonColors.Surface
    ) {
        Column(
            modifier = Modifier
                .fillMaxWidth()
                .navigationBarsPadding()
                .padding(horizontal = 20.dp, vertical = 8.dp)
        ) {
            Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                Text(
                    text = reply.displayForum,
                    fontSize = 18.sp,
                    fontWeight = FontWeight.Bold,
                    color = NeonColors.Ink
                )
                PillTag(
                    text = if (reply.hasGrade) "Lv.${reply.level}" else "等级缺失",
                    fg = if (reply.hasGrade) NeonColors.Emerald else NeonColors.Amber,
                    bg = if (reply.hasGrade) NeonColors.EmeraldTint else NeonColors.AmberTint,
                    border = if (reply.hasGrade) NeonColors.EmeraldBorder else NeonColors.AmberBorder
                )
            }
            Spacer(modifier = Modifier.height(6.dp))
            Text(
                text = "${reply.time}  ·  ${reply.type}  ·  ${reply.author}",
                fontSize = 12.5.sp,
                color = NeonColors.Muted
            )
            if (reply.title.isNotBlank()) {
                Spacer(modifier = Modifier.height(4.dp))
                Text(
                    text = "原帖标题：${reply.title}",
                    fontSize = 12.5.sp,
                    color = NeonColors.InkSoft
                )
            }
            if (reply.levelSource.isNotBlank()) {
                Spacer(modifier = Modifier.height(4.dp))
                Text(
                    text = reply.levelSource,
                    fontSize = 11.5.sp,
                    color = NeonColors.Faint
                )
            }
            Spacer(modifier = Modifier.height(12.dp))
            Surface(
                modifier = Modifier
                    .fillMaxWidth()
                    .height(210.dp),
                shape = RoundedCornerShape(12.dp),
                color = NeonColors.SurfaceAlt,
                border = BorderStroke(1.dp, NeonColors.Border)
            ) {
                SelectionContainer {
                    Text(
                        text = reply.content.ifBlank { "（无文本内容）" },
                        fontSize = 14.5.sp,
                        lineHeight = 22.sp,
                        color = NeonColors.Ink,
                        modifier = Modifier
                            .fillMaxSize()
                            .verticalScroll(rememberScrollState())
                            .padding(14.dp)
                    )
                }
            }
            Spacer(modifier = Modifier.height(14.dp))
            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.spacedBy(10.dp)
            ) {
                OutlinedButton(
                    onClick = { onCopy(reply.content) },
                    shape = RoundedCornerShape(10.dp),
                    modifier = Modifier.weight(1f)
                ) {
                    Icon(Icons.Rounded.ContentCopy, contentDescription = null, modifier = Modifier.size(16.dp))
                    Spacer(modifier = Modifier.width(6.dp))
                    Text("复制正文")
                }
                Button(
                    onClick = { onOpenUrl(reply.url) },
                    enabled = Reports.isPublicTiebaLink(reply.url),
                    shape = RoundedCornerShape(10.dp),
                    colors = ButtonDefaults.buttonColors(containerColor = NeonColors.Brand),
                    modifier = Modifier.weight(1f)
                ) {
                    Icon(Icons.AutoMirrored.Rounded.OpenInNew, contentDescription = null, modifier = Modifier.size(16.dp))
                    Spacer(modifier = Modifier.width(6.dp))
                    Text("打开原帖")
                }
            }
            Spacer(modifier = Modifier.height(16.dp))
        }
    }
}

private fun queryFileName(context: Context, uri: Uri): String? {
    return try {
        context.contentResolver.query(uri, arrayOf(OpenableColumns.DISPLAY_NAME), null, null, null)?.use { cursor ->
            if (cursor.moveToFirst()) cursor.getString(0) else null
        }
    } catch (_: Exception) {
        null
    }
}
