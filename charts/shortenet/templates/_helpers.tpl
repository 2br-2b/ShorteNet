{{- define "shortenet.labels" -}}
app.kubernetes.io/name: shortenet
app.kubernetes.io/instance: {{ .Release.Name }}
{{- end }}
